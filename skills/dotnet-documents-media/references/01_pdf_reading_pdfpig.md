# PDF Reading & Extraction with `PdfPig` (.NET 8--10)

## Contents

- [1. Header Validation & Bounded Extraction](#1-header-validation--bounded-extraction)
- [2. Word & Region Extraction](#2-word--region-extraction)
- [3. Embedded Images & Metadata](#3-embedded-images--metadata)
- [4. Library Comparison & Checklist](#4-library-comparison--checklist)

## 1. Header Validation & Bounded Extraction

`PdfPig` (`Apache-2.0`) is a fully managed, read-only PDF parser with zero
native dependencies. Before opening untrusted uploads, verify the `%PDF-`
header prefix and cap both input byte length and page count.

```csharp
using UglyToad.PdfPig;

internal sealed record ExtractedPage(int Number, string Text, int WordCount);

internal static class SafePdfReader
{
    private const long MaxBytes = 25 * 1024 * 1024;
    private const int MaxPages = 200;
    private static readonly byte[] PdfMagic = "%PDF-"u8.ToArray();

    internal static IReadOnlyList<ExtractedPage> ExtractPages(Stream stream)
    {
        if (!stream.CanSeek || stream.Length > MaxBytes)
        {
            throw new InvalidOperationException("PDF stream must be seekable and within size limits.");
        }

        Span<byte> header = stackalloc byte[5];
        int read = stream.Read(header);
        stream.Position = 0;
        if (read < 5 || !header.SequenceEqual(PdfMagic))
        {
            throw new InvalidDataException("Stream does not start with a valid %PDF- header.");
        }

        using PdfDocument document = PdfDocument.Open(stream);
        if (document.NumberOfPages > MaxPages)
        {
            throw new InvalidOperationException("PDF exceeds maximum allowed page count.");
        }

        var pages = new List<ExtractedPage>(document.NumberOfPages);
        foreach (var page in document.GetPages())
        {
            pages.Add(new ExtractedPage(page.Number, page.Text, page.GetWords().Count()));
        }

        return pages;
    }
}
```

## 2. Word & Region Extraction

- Prefer `page.GetWords()` over raw `page.Text` for invoices, forms, and
  tabular layouts where coordinates carry meaning.
- Remember PDF coordinates originate at the **bottom-left** of the page.
- Group words into rows by rounding/binning `word.BoundingBox.Bottom`, then
  sort each row left-to-right by `BoundingBox.Left`.
- Normalize extracted text (trim, collapse runs of whitespace) before indexing
  or downstream parsing.

## 3. Embedded Images & Metadata

- Read `document.Information` (`Title`, `Author`, `Subject`, `Creator`,
  `Producer`) defensively; fields may be `null` or malformed.
- When extracting images via `page.GetImages()`, check
  `image.TryGetPng(out var pngBytes)` first and apply a max-dimension/count cap
  to avoid memory exhaustion from embedded raster bombs.

## 4. Library Comparison & Checklist

| Feature | `PdfPig` | `PdfSharpCore` | `iTextSharp` |
| --- | --- | --- | --- |
| Read text/words | `[+]` Full | Limited | Full |
| Create/merge PDFs | `[-]` No | `[+]` Yes | Yes |
| License | `Apache-2.0` | `MIT` | AGPL / Commercial |

- `[+]` Always wrap `PdfDocument` in `using`.
- `[+]` Validate `%PDF-` header, max byte length, and max page count.
- `[+]` Wrap `PdfDocument.Open` in explicit malformed-file handling.
- `[+]` Process large PDFs page-by-page rather than concatenating unbounded text.
