using UglyToad.PdfPig;

namespace Example.PdfPipeline;

internal sealed record ExtractedPageSummary(int PageNumber, int WordCount, string Preview);

internal sealed class BoundedPdfTextExtractor(long maxBytes = 25 * 1024 * 1024, int maxPages = 200)
{
    private static readonly byte[] PdfMagic = "%PDF-"u8.ToArray();

    internal IReadOnlyList<ExtractedPageSummary> Extract(Stream pdfStream, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (!pdfStream.CanSeek || pdfStream.Length > maxBytes)
        {
            throw new InvalidOperationException("PDF stream must be seekable and within size limits.");
        }

        Span<byte> header = stackalloc byte[5];
        int bytesRead = pdfStream.Read(header);
        pdfStream.Position = 0;

        if (bytesRead < 5 || !header.SequenceEqual(PdfMagic))
        {
            throw new InvalidDataException("Invalid PDF header signature.");
        }

        using PdfDocument document = PdfDocument.Open(pdfStream);
        if (document.NumberOfPages > maxPages)
        {
            throw new InvalidOperationException("PDF exceeds maximum allowed page count.");
        }

        var summaries = new List<ExtractedPageSummary>(document.NumberOfPages);
        foreach (var page in document.GetPages())
        {
            ct.ThrowIfCancellationRequested();
            string text = page.Text.Trim();
            string preview = text.Length > 120 ? text[..120] : text;
            summaries.Add(new ExtractedPageSummary(page.Number, page.GetWords().Count(), preview));
        }

        return summaries;
    }
}
