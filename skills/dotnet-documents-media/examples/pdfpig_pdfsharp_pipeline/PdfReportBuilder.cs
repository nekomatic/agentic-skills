using PdfSharpCore;
using PdfSharpCore.Drawing;
using PdfSharpCore.Pdf;

namespace Example.PdfPipeline;

internal sealed class PdfReportBuilder
{
    internal byte[] BuildSummaryReport(
        string title,
        IReadOnlyList<ExtractedPageSummary> pages,
        CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        using var document = new PdfDocument();
        document.Info.Title = title;

        var titleFont = new XFont("Arial", 16, XFontStyle.Bold);
        var bodyFont = new XFont("Arial", 10, XFontStyle.Regular);

        PdfPage page = document.AddPage();
        page.Size = PageSize.A4;
        double y = 76;

        XGraphics gfx = XGraphics.FromPdfPage(page);
        try
        {
            gfx.DrawString(title, titleFont, XBrushes.Black, new XRect(40, 36, page.Width - 80, 26), XStringFormats.CenterLeft);

            foreach (ExtractedPageSummary item in pages)
            {
                ct.ThrowIfCancellationRequested();
                if (y > page.Height - 48)
                {
                    gfx.Dispose();
                    page = document.AddPage();
                    page.Size = PageSize.A4;
                    gfx = XGraphics.FromPdfPage(page);
                    y = 40;
                }

                string line = $"Page {item.PageNumber} ({item.WordCount} words): {item.Preview}";
                gfx.DrawString(line, bodyFont, XBrushes.Black, new XRect(40, y, page.Width - 80, 16), XStringFormats.CenterLeft);
                y += 18;
            }
        }
        finally
        {
            gfx.Dispose();
        }

        using var output = new MemoryStream();
        document.Save(output, closeStream: false);
        return output.ToArray();
    }
}
