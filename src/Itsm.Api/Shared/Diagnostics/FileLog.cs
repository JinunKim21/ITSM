using System.Globalization;
using Serilog;
using Serilog.Debugging;
using Serilog.Extensions.Logging;

namespace Itsm.Api.Shared.Diagnostics;

/// <summary>
/// 날짜별 파일 로그(itsm-yyyyMMdd.log). 설정 FileLog:Enabled / Directory(상대 경로면 앱 폴더 기준) / RetainedDays.
/// 운영에서는 배포할 때 앱 폴더를 비우면 로그도 지워지므로 Directory를 앱 폴더 밖(예: D:\Logs\Itsm)으로 둘 것.
/// 티켓 본문·댓글·비밀번호는 로그에 쓰지 않는다.
/// </summary>
public static class FileLog
{
    private const long MaxFileBytes = 100 * 1024 * 1024;

    public static void AddFileLog(this WebApplicationBuilder builder)
    {
        var config = builder.Configuration.GetSection("FileLog");
        if (!config.GetValue("Enabled", true)) return;

        // 폴더에 쓸 권한이 없는 등 로그 자체의 실패는 앱을 멈추지 않고 콘솔 오류로만 알린다.
        SelfLog.Enable(Console.Error);

        var directory = Path.Combine(builder.Environment.ContentRootPath, config["Directory"] is { Length: > 0 } d ? d : "logs");
        var logger = new LoggerConfiguration()
            .MinimumLevel.Verbose() // 무엇을 남길지는 Logging:LogLevel이 정한다
            .WriteTo.File(
                Path.Combine(directory, "itsm-.log"),
                formatProvider: CultureInfo.InvariantCulture,
                outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] {SourceContext} {Message:lj}{NewLine}{Exception}",
                rollingInterval: RollingInterval.Day,
                fileSizeLimitBytes: MaxFileBytes,
                rollOnFileSizeLimit: true,
                retainedFileCountLimit: null,
                retainedFileTimeLimit: TimeSpan.FromDays(Math.Max(1, config.GetValue("RetainedDays", 30))))
            .CreateLogger();

        // AddSerilog()를 쓰지 말 것: 파일만 모든 수준(Trace)을 받게 하는 필터를 함께 걸어 요청 내용(댓글·본문)까지 기록된다.
        // 팩터리로 등록해야 앱이 끝날 때 컨테이너가 파일을 닫는다.
        builder.Services.AddSingleton<ILoggerProvider>(_ => new SerilogLoggerProvider(logger, dispose: true));
        // 파일에는 정상 SQL(30초 폴링마다 쌓임)과 외부 호출 주소(Graph — 직원 이메일이 들어 있음)를 남기지 않는다. 실패는 남는다.
        builder.Logging.AddFilter<SerilogLoggerProvider>("Microsoft.EntityFrameworkCore.Database.Command", LogLevel.Warning);
        builder.Logging.AddFilter<SerilogLoggerProvider>("System.Net.Http.HttpClient", LogLevel.Warning);
    }
}
