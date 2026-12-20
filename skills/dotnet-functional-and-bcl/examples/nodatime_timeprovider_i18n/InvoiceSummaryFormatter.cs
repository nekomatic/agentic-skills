using System.Globalization;
using Jeffijoe.MessageFormat;

namespace Example.TimeAndI18n;

internal readonly record struct InvoiceWireAmount(string CurrencyCode, decimal Value) : ISpanFormattable
{
    public bool TryFormat(
        Span<char> destination,
        out int charsWritten,
        ReadOnlySpan<char> format,
        IFormatProvider? provider)
    {
        if (CurrencyCode.Length + 1 > destination.Length)
        {
            charsWritten = 0;
            return false;
        }

        CurrencyCode.AsSpan().CopyTo(destination);
        destination[CurrencyCode.Length] = ' ';

        // Wire format stays invariant regardless of host OS locale.
        IFormatProvider active = provider ?? CultureInfo.InvariantCulture;
        ReadOnlySpan<char> activeFormat = format.IsEmpty ? "F2" : format;

        if (!Value.TryFormat(destination[(CurrencyCode.Length + 1)..], out int amountWritten, activeFormat, active))
        {
            charsWritten = 0;
            return false;
        }

        charsWritten = CurrencyCode.Length + 1 + amountWritten;
        return true;
    }

    public string ToString(string? format, IFormatProvider? formatProvider) =>
        string.Create(
            formatProvider ?? CultureInfo.InvariantCulture,
            $"{CurrencyCode} {Value.ToString(format ?? "F2", formatProvider ?? CultureInfo.InvariantCulture)}");
}

internal sealed class InvoiceSummaryFormatter(MessageFormatter formatter)
{
    // Trusted translator-owned ICU MessageFormat pattern (never built from untrusted input).
    private const string PendingPattern =
        "{count, plural, one {You have # pending invoice.} other {You have # pending invoices.}}";

    internal string FormatPendingCount(int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        return formatter.FormatMessage(
            PendingPattern,
            new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                ["count"] = count
            });
    }
}
