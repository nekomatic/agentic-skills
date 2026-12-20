using Dapper;

namespace Example.Data.DapperAot;

internal sealed record InvoiceSummary(Guid Id, decimal Total, string Status);

internal sealed record DailyTotalRow(DateTimeOffset Day, long TotalCents);

internal sealed record CustomerImportRow(string CustomerNumber, string DisplayName);

internal sealed record LedgerEntryRow
{
    [DbValue(Name = "entry_id")]
    public required Guid EntryId { get; init; }

    [DbValue(Name = "amount_cents")]
    public required long AmountCents { get; init; }

    [DbValue(Name = "posted_utc")]
    public required DateTimeOffset PostedUtc { get; init; }
}
