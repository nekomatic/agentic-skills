using System.Data.Common;
using Dapper;

namespace Example.Data.DapperAot;

[DapperAot]
internal sealed class InvoiceQueries(DbConnection connection)
{
    public Task<InvoiceSummary?> GetByIdAsync(
        Guid tenantId,
        Guid invoiceId,
        CancellationToken ct) =>
        connection.QuerySingleOrDefaultAsync<InvoiceSummary>(
            new CommandDefinition(
                commandText: """
                    SELECT id, total, status
                    FROM invoices
                    WHERE tenant_id = @tenantId AND id = @invoiceId
                    """,
                parameters: new { tenantId, invoiceId },
                commandTimeout: 10,
                cancellationToken: ct));

    public async Task<IReadOnlyList<LedgerEntryRow>> ListLedgerAsync(
        Guid tenantId,
        string sortKey,
        string sortDirection,
        int limit,
        CancellationToken ct)
    {
        var safeLimit = Math.Clamp(limit, 1, 100);
        var orderClause = (sortKey.ToLowerInvariant(), sortDirection.ToLowerInvariant()) switch
        {
            ("amount", "asc") => "amount_cents ASC, entry_id ASC",
            ("amount", "desc") => "amount_cents DESC, entry_id ASC",
            ("posted", "asc") => "posted_utc ASC, entry_id ASC",
            _ => "posted_utc DESC, entry_id ASC"
        };

        var sql = $"""
            SELECT entry_id, amount_cents, posted_utc
            FROM ledger_entries
            WHERE tenant_id = @tenantId
            ORDER BY {orderClause}
            LIMIT @limit
            """;

        var rows = await connection.QueryAsync<LedgerEntryRow>(
            new CommandDefinition(
                commandText: sql,
                parameters: new { tenantId, limit = safeLimit },
                commandTimeout: 10,
                cancellationToken: ct));

        return rows.AsList();
    }
}
