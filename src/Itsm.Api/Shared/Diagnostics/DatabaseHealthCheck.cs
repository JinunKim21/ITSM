using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Itsm.Api.Shared.Diagnostics;

/// <summary>
/// DB에 연결해 쿼리 하나가 되는지 확인한다. DbContext를 쓰면 순간 끊김 재시도(DbRetry) 때문에 답이 늦어지므로 직접 연결한다.
/// </summary>
public sealed class DatabaseHealthCheck(IConfiguration configuration) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default)
    {
        try
        {
            var connectionString = new SqlConnectionStringBuilder(configuration.GetConnectionString("DefaultConnection"))
            {
                ConnectTimeout = 3,
                ConnectRetryCount = 0,
            }.ConnectionString;

            await using var connection = new SqlConnection(connectionString);
            await connection.OpenAsync(ct);
            await using var command = new SqlCommand("SELECT 1", connection) { CommandTimeout = 3 };
            await command.ExecuteScalarAsync(ct);
            return HealthCheckResult.Healthy();
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("DB에 연결할 수 없습니다.", ex);
        }
    }
}
