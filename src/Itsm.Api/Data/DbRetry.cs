using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;

namespace Itsm.Api.Data;

/// <summary>
/// DB가 순간적으로 끊겼을 때(네트워크 순단, SQL Server 재시작·장애 조치, 교착 상태) 잠깐 뒤 다시 시도한다.
/// 조회와 SaveChanges 한 번은 EF가 알아서 재시도한다. 직접 트랜잭션을 여는 코드는 EF가 어디서부터 다시 해야 하는지
/// 모르므로 BeginTransactionAsync를 바로 부르면 예외가 난다 — 대신 <see cref="InTransactionAsync"/>를 쓸 것.
/// </summary>
public static class DbRetry
{
    private const int MaxRetries = 3;
    private static readonly TimeSpan MaxDelay = TimeSpan.FromSeconds(3);

    /// <summary>EF 기본 목록(Azure SQL 위주)에 없는, 사내 SQL Server가 재시작할 때 나는 오류.</summary>
    private static readonly int[] ExtraTransientErrors =
    [
        2, 53, 10061, // 서버에 연결할 수 없음
        596,          // 세션이 강제로 끊김
        6005,         // 서버 종료 중
    ];

    /// <summary>UseSqlServer의 옵션 — 운영과 테스트가 같은 설정을 쓰도록 한곳에 둔다.</summary>
    public static void Configure(SqlServerDbContextOptionsBuilder sql) =>
        sql.EnableRetryOnFailure(MaxRetries, MaxDelay, ExtraTransientErrors);

    /// <summary>
    /// operation을 트랜잭션 안에서 실행하고 커밋한다. 순간 끊김이면 처음부터 전부 다시 실행한다.
    /// <list type="bullet">
    /// <item>operation은 여러 번 불릴 수 있다: 엔티티를 안에서 새로 읽거나 만들고, 메일 발송 같은 DB 밖의 일은 하지 말 것.</item>
    /// <item>operation 안에서 커밋하지 말 것. 실패 결과를 돌려줄 때는 저장(SaveChanges) 전이어야 한다.</item>
    /// </list>
    /// </summary>
    /// <param name="isCommitted">
    /// 커밋 도중 끊기면 저장됐는지 알 수 없다. 그대로 다시 하면 티켓이 두 번 생길 수 있으므로, 이미 저장됐는지 DB에서 확인한다.
    /// </param>
    public static Task<T> InTransactionAsync<T>(
        AppDbContext db, Func<CancellationToken, Task<T>> operation, Func<T, Task<bool>> isCommitted, CancellationToken ct)
    {
        var attempt = 0;
        var committing = false;
        T result = default!;

        return db.Database.CreateExecutionStrategy().ExecuteAsync(
            0,
            async (_, _, token) =>
            {
                // 이전 시도에서 추적하던 엔티티가 남아 있으면 이미 저장된 것으로 여겨 빠지거나 두 번 저장된다.
                if (attempt++ > 0) db.ChangeTracker.Clear();
                committing = false;

                await using var tx = await db.Database.BeginTransactionAsync(token);
                result = await operation(token);

                // 여기부터는 사용자가 창을 닫아도(요청 취소) 끝까지 한다 — 저장은 됐는데 중간에 멈춰
                // 호출자가 알림 메일을 만들지 못하는 일이 없게.
                committing = true;
                await tx.CommitAsync(CancellationToken.None);
                return result;
            },
            async (_, _, _) => new ExecutionResult<T>(committing && await isCommitted(result), result),
            ct);
    }
}
