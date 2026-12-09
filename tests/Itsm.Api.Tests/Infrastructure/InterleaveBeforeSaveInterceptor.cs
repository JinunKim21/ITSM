using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Itsm.Api.Tests.Infrastructure;

/// <summary>
/// "동시 요청"을 결정적으로 재현하는 인터셉터. 이 인터셉터가 붙은 컨텍스트가 저장하기 직전에(=이미 티켓을 읽은 뒤)
/// 다른 컨텍스트로 같은 티켓을 먼저 수정하는 작업을 딱 한 번 끼워 넣는다. 실제 스레드 경합에 기대지 않으므로 매번 같은 결과가 나온다.
/// </summary>
public sealed class InterleaveBeforeSaveInterceptor : SaveChangesInterceptor
{
    private readonly Func<DbContext, bool> _when;
    private readonly Func<Task> _concurrentWrite;
    private bool _fired;

    /// <param name="when">이번 저장에 끼워 넣을지 판단(예: 특정 티켓이 변경 대상일 때만).</param>
    /// <param name="concurrentWrite">다른 컨텍스트로 수행할 "먼저 도착한 요청".</param>
    public InterleaveBeforeSaveInterceptor(Func<DbContext, bool> when, Func<Task> concurrentWrite)
    {
        _when = when;
        _concurrentWrite = concurrentWrite;
    }

    public bool Fired => _fired;

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (!_fired && eventData.Context is { } ctx && _when(ctx))
        {
            _fired = true;
            await _concurrentWrite();
        }
        return result;
    }
}
