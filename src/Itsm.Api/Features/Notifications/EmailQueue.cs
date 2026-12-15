using System.Threading.Channels;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;

namespace Itsm.Api.Features.Notifications;

/// <summary>보낼 메일 한 통. 받는 사람 한 명(사람마다 본문의 "회원님의 역할"이 달라서).</summary>
public sealed record EmailMessage(string ToAddress, string ToName, string Subject, string HtmlBody, string TextBody);

/// <summary>
/// 메일 발송 대기열. 요청 처리(티켓 생성 등)는 메일을 넣기만 하고 바로 응답한다 —
/// SMTP가 느리거나 죽어 있어도 티켓 저장이 실패하거나 늦어지지 않게.
/// 실제 발송은 EmailDispatchService(백그라운드)가 한다. 서버가 재시작되면 아직 못 보낸 메일은 사라진다(이 규모에선 허용).
/// </summary>
public interface IEmailQueue
{
    void Enqueue(EmailMessage message);
}

public sealed class EmailQueue : IEmailQueue
{
    private readonly Channel<(EmailMessage Message, int Attempt)> _channel =
        Channel.CreateUnbounded<(EmailMessage, int)>();

    public ChannelReader<(EmailMessage Message, int Attempt)> Reader => _channel.Reader;

    public void Enqueue(EmailMessage message) => _channel.Writer.TryWrite((message, 0));

    /// <summary>실패한 메일을 delay 뒤 다시 넣는다(그동안 다른 메일 발송을 막지 않도록 대기열 밖에서 기다림).</summary>
    public void Retry(EmailMessage message, int attempt, TimeSpan delay, CancellationToken ct) =>
        _ = Task.Delay(delay, ct).ContinueWith(
            _ => _channel.Writer.TryWrite((message, attempt)),
            CancellationToken.None, TaskContinuationOptions.OnlyOnRanToCompletion, TaskScheduler.Default);
}

/// <summary>SMTP로 한 통 보내기. 테스트에서 바꿔 끼울 수 있게 분리.</summary>
public interface IEmailSender
{
    Task SendAsync(EmailMessage message, CancellationToken ct = default);
}

public sealed class SmtpEmailSender : IEmailSender
{
    private readonly SmtpOptions _smtp;

    public SmtpEmailSender(IOptions<SmtpOptions> smtp) => _smtp = smtp.Value;

    public async Task SendAsync(EmailMessage message, CancellationToken ct = default)
    {
        var mime = new MimeMessage();
        mime.From.Add(new MailboxAddress(_smtp.FromName, _smtp.FromAddress));
        mime.To.Add(new MailboxAddress(message.ToName, message.ToAddress));
        mime.Subject = message.Subject;
        mime.Body = new BodyBuilder { HtmlBody = message.HtmlBody, TextBody = message.TextBody }.ToMessageBody();

        using var client = new SmtpClient { Timeout = 30_000 };
        await client.ConnectAsync(_smtp.Host, _smtp.Port,
            _smtp.UseStartTls ? SecureSocketOptions.StartTls : SecureSocketOptions.None, ct);
        if (!string.IsNullOrEmpty(_smtp.UserName) && client.Capabilities.Contains(SmtpCapability.Authentication))
            await client.AuthenticateAsync(_smtp.UserName, _smtp.Password, ct);
        await client.SendAsync(mime, ct);
        await client.DisconnectAsync(true, ct);
    }
}

/// <summary>대기열의 메일을 하나씩 보낸다. 실패하면 30초·2분 뒤 다시 넣어 두 번 더 시도하고, 그래도 안 되면 로그만 남긴다.</summary>
public sealed class EmailDispatchService : BackgroundService
{
    private static readonly TimeSpan[] RetryDelays = [TimeSpan.FromSeconds(30), TimeSpan.FromMinutes(2)];

    private readonly EmailQueue _queue;
    private readonly IEmailSender _sender;
    private readonly ILogger<EmailDispatchService> _logger;

    public EmailDispatchService(EmailQueue queue, IEmailSender sender, ILogger<EmailDispatchService> logger)
    {
        _queue = queue;
        _sender = sender;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var (message, attempt) in _queue.Reader.ReadAllAsync(stoppingToken))
        {
            try
            {
                await _sender.SendAsync(message, stoppingToken);
                _logger.LogInformation("알림 메일 발송: {To} / {Subject}", message.ToAddress, message.Subject);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex) when (attempt < RetryDelays.Length)
            {
                _logger.LogWarning(ex, "알림 메일 발송 실패({Attempt}회째), {Delay} 뒤 재시도: {To}", attempt + 1, RetryDelays[attempt], message.ToAddress);
                _queue.Retry(message, attempt + 1, RetryDelays[attempt], stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "알림 메일 발송 포기: {To} / {Subject}", message.ToAddress, message.Subject);
            }
        }
    }
}
