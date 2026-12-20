# Examples

Original MIT-licensed `.NET 8--10` integration skeletons demonstrating bounded
document, image, and email pipelines. These folders are focused source subsets
(not buildable solutions) and contain zero binaries or build outputs.

| Folder | Pairs With Reference | Key Patterns |
| --- | --- | --- |
| `pdfpig_pdfsharp_pipeline/` | `01`, `02`, `06` | `%PDF-` header validation, bounded `PdfPig` page extraction, `PdfSharpCore` `MemoryStream` summary report |
| `imagesharp_bounded_resize/` | `03`, `06` | `Image.IdentifyAsync` pre-flight check, `MemoryAllocatorOptions` cap, single-pass `Mutate` resize, WebP output |
| `mimekit_dkim_async/` | `04`, `06` | `MailboxAddress.TryParse`, `BodyBuilder` multipart message, `DkimSigner`, `MailKit` async `SmtpClient` STARTTLS |

All examples use `internal sealed` defaults, explicit `CancellationToken` flow,
zero `null!`/`default!`/`!.` suppressions, and target `net8.0;net9.0;net10.0`.
Note the `SixLabors.ImageSharp` split license before adopting commercially.
