using Dapper;
using Microsoft.Data.SqlClient;

namespace Example.Data.DapperAot;

internal static class BulkImportWriter
{
    public static async Task<int> BulkInsertCustomersAsync(
        SqlConnection connection,
        IAsyncEnumerable<CustomerImportRow> customers,
        CancellationToken ct)
    {
        using var bulk = new SqlBulkCopy(connection)
        {
            DestinationTableName = "dbo.Customers",
            EnableStreaming = true,
            BatchSize = 5000,
            BulkCopyTimeout = 60,
            ColumnMappings =
            {
                { nameof(CustomerImportRow.CustomerNumber), nameof(CustomerImportRow.CustomerNumber) },
                { nameof(CustomerImportRow.DisplayName), nameof(CustomerImportRow.DisplayName) }
            }
        };

        await using var reader = TypeAccessor.CreateDataReader(
            customers,
            [nameof(CustomerImportRow.CustomerNumber), nameof(CustomerImportRow.DisplayName)]);

        await bulk.WriteToServerAsync(reader, ct);
        return bulk.RowsCopied;
    }
}
