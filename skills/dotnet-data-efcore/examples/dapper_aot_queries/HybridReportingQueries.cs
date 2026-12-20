using System.Data.Common;
using Dapper;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Example.Data.DapperAot;

[DapperAot]
internal sealed class HybridReportingQueries(DbContext dbContext)
{
    public async Task<IReadOnlyList<DailyTotalRow>> GetDailyTotalsAsync(
        Guid tenantId,
        int maxDays,
        CancellationToken ct)
    {
        var safeDays = Math.Clamp(maxDays, 1, 90);
        DbConnection conn = dbContext.Database.GetDbConnection();
        DbTransaction? tx = dbContext.Database.CurrentTransaction?.GetDbTransaction();

        var rows = await conn.QueryAsync<DailyTotalRow>(
            new CommandDefinition(
                commandText: """
                    SELECT date_trunc('day', created_at) AS Day,
                           SUM(total_cents) AS TotalCents
                    FROM orders
                    WHERE tenant_id = @tenantId
                    GROUP BY 1
                    ORDER BY 1 DESC
                    LIMIT @maxDays
                    """,
                parameters: new { tenantId, maxDays = safeDays },
                transaction: tx,
                commandTimeout: 15,
                cancellationToken: ct));

        return rows.AsList();
    }
}
