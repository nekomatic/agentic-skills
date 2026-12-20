# PDF Generation & Merging with `PdfSharpCore` (.NET 8--10)

## Contents

- [1. Creating Documents & `XGraphics` Scope](#1-creating-documents--xgraphics-scope)
- [2. Tables, Alignment & Multi-Page Overflow](#2-tables-alignment--multi-page-overflow)
- [3. Images & Merging Existing PDFs](#3-images--merging-existing-pdfs)
- [4. Checklist](#4-checklist)

## 1. Creating Documents & `XGraphics` Scope

`PdfSharpCore` (`MIT`) is a fully managed cross-platform library providing a
GDI+-style `XGraphics` drawing surface (coordinates in points: `1/72 inch`;
multiply millimeters by `72.0 / 25.4`).

- Reuse `XFont` instances across pages instead of recreating them per line.
- Create and dispose one `XGraphics` per page inside a `using` block.
- In web apps and workers, save output to a `MemoryStream` and reset
  `Position = 0` instead of writing temp files to disk.

```csharp
using PdfSharpCore;
using PdfSharpCore.Drawing;
using PdfSharpCore.Pdf;

internal static class MinimalReportWriter
{
    internal static byte[] RenderSummary(string title, IReadOnlyList<string> lines)
    {
        using var document = new PdfDocument();
        document.Info.Title = title;

        var titleFont = new XFont("Arial", 18, XFontStyle.Bold);
        var bodyFont = new XFont("Arial", 10, XFontStyle.Regular);

        PdfPage page = document.AddPage();
        page.Size = PageSize.A4;

        using (XGraphics gfx = XGraphics.FromPdfPage(page))
        {
            gfx.DrawString(
                title,
                titleFont,
                XBrushes.Black,
                new XRect(40, 36, page.Width - 80, 28),
                XStringFormats.CenterLeft);

            double y = 78;
            foreach (string line in lines)
            {
                if (y > page.Height - 50)
                {
                    break;
                }

                gfx.DrawString(
                    line,
                    bodyFont,
                    XBrushes.Black,
                    new XRect(40, y, page.Width - 80, 16),
                    XStringFormats.CenterLeft);
                y += 18;
            }
        }

        using var ms = new MemoryStream();
        document.Save(ms, closeStream: false);
        return ms.ToArray();
    }
}
```

## 2. Tables, Alignment & Multi-Page Overflow

- Use `XRect` with `XStringFormats` (`CenterLeft`, `Center`, `CenterRight`)
  rather than manual pixel offsets.
- Pre-calculate column widths and track current `y` position; when `y` exceeds
  `page.Height - bottomMargin`, dispose the current `XGraphics`, add a new
  `PdfPage`, and redraw table headers.

## 3. Images & Merging Existing PDFs

- Preserve aspect ratio by computing `targetHeight = targetWidth * (logo.PixelHeight / (double)logo.PixelWidth)`.
- When merging PDFs, open each source with `PdfReader.Open(stream, PdfDocumentOpenMode.Import)` inside a `using` block, enforce a total-page cap, and copy pages into the output `PdfDocument`.
- Verify fonts on Linux containers (bundle open-licensed TTF fonts or configure a custom `IFontResolver`).

## 4. Checklist

- `[+]` Dispose `PdfDocument` and every per-page `XGraphics`.
- `[+]` Use `PdfDocumentOpenMode.Import` when merging read-only inputs.
- `[+]` Enforce maximum page counts and font availability in containers.
- `[+]` Test generated output in multiple viewers (Chrome, Acrobat, Preview).
