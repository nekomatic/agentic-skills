---
name: dotnet-documents-media
description: >-
  Extract, generate, resize, sign, send, and full-text index documents, images,
  and email messages in .NET 8 to .NET 10 using managed libraries with strict
  memory and decompression bounds. USE FOR: PdfPig PDF text and image extraction,
  PdfSharpCore PDF creation and merging, SixLabors.ImageSharp decoding, resizing,
  and pixel limits, MimeKit and MailKit MIME/DKIM/async SMTP/IMAP, and
  Lucene.NET embedded indexing, SearcherManager NRT search, and query caps. DO
  NOT USE FOR: ASP.NET Core upload middleware, SaaS billing/SMS webhooks, game
  engines, native P/Invoke interop, or standalone read-only PR audits.
license: MIT
compatibility: ".NET 8, .NET 9, .NET 10 (C# 12/13/14). Passive engineering skill; no build or media file execution required."
metadata:
  style: tech
---

# .NET Documents, Media, Email & Embedded Search (.NET 8--10)

This thematic skill consolidates fully managed document reading and creation,
cross-platform image processing, standards-compliant MIME/DKIM email transport,
and embedded full-text search for `.NET 8`, `.NET 9`, and `.NET 10`.

## Version, License & API Boundary

- **Target frameworks**: Target `net8.0`, `net9.0`, and `net10.0` exclusively.
  Exclude post-`.NET 10` previews and TFMs.
- **License notices**:
  - `PdfPig` (`Apache-2.0`), `PdfSharpCore` (`MIT`), `MimeKit`/`MailKit` (`MIT`),
    `Lucene.Net` (`Apache-2.0`).
  - `SixLabors.ImageSharp`: **Split License** -- Apache-2.0 for open-source or
    organizations below the commercial revenue threshold; commercial license
    required above threshold. Verify licensing before production deployment.
- **Legacy replacement**: Use `MailKit` + `MimeKit` instead of deprecated
  `System.Net.Mail.SmtpClient`. Use `ImageSharp` (or another cross-platform
  library) instead of Windows-only `System.Drawing.Common`.
- **Untrusted input posture**: Treat every uploaded PDF, image, MIME message,
  and search query string as untrusted input subject to strict byte, dimension,
  page, attachment, and clause caps.

## How to Use This Skill

1. Identify the media/document modality (PDF read, PDF write, image transform,
   MIME/email transport, or embedded full-text search).
2. Read the **Mental Model** invariants below to ensure decompression, memory,
   and transport security limits are applied up front.
3. Open only the single matching reference file from the **Capability Index**.
4. Inspect the matching skeleton under [examples/README.md](examples/README.md)
   for end-to-end bounded pipeline wiring.
5. Walk the **Pre-Flight Checklist** before finishing any document, image,
   email, or search change.

## Mental Model -- Six Invariants

1. **Validate magic headers and enforce hard ceilings before decoding.** Check
   `%PDF-` headers, cap PDF page count and input stream size, and inspect image
   dimensions (`IdentifyAsync`) before allocating full pixel buffers to block
   decompression bombs.
2. **Every decoder and buffer is disposable.** Always wrap `PdfDocument`,
   `XGraphics`, `Image`, `SmtpClient`, `ImapClient`, `IndexWriter`,
   `DirectoryReader`, and analyzers in `using` blocks.
3. **Single-pass processing beats chained allocations.** Chain image operations
   in one `Mutate(...)` call and resize *before* blurring/sharpening. Commit
   `Lucene.Net` batches once rather than per document.
4. **Encrypt and authenticate email transport end-to-end.** Always connect with
   `SecureSocketOptions.StartTls` or `SslOnConnect` (never `None`), sign
   outbound mail with DKIM, validate addresses via `MailboxAddress.TryParse`,
   and keep SMTP credentials in secret stores.
5. **Re-use near-real-time search readers safely.** Use `SearcherManager` with
   `Acquire()` / `Release()` in `try/finally` instead of reopening
   `DirectoryReader` per query, and cap query length, `maxResults`, and fuzzy
   edit distance.
6. **Stream and propagate cancellation.** Prefer stream overloads over temp
   files, pass `CancellationToken` through async I/O, and default service
   classes to `internal sealed` with zero unflagged `null!`/`default!`/`!.`.

## Capability Index

- [01_pdf_reading_pdfpig.md](references/01_pdf_reading_pdfpig.md):
  `PdfPig` text/word/letter extraction, bounding-box region parsing, metadata,
  image extraction (`TryGetPng`), and `%PDF-` header + page caps.
- [02_pdf_generation_pdfsharpcore.md](references/02_pdf_generation_pdfsharpcore.md):
  `PdfSharpCore` `XGraphics` layout, tables, shapes, embedded images,
  multi-page headers/footers, PDF merging (`Import`), and `MemoryStream` output.
- [03_images_imagesharp_and_limits.md](references/03_images_imagesharp_and_limits.md):
  `SixLabors.ImageSharp` split license, `IdentifyAsync` pre-flight check,
  `MemoryAllocatorOptions` pool caps, `Mutate` resizing/cropping/filtering,
  WebP encoding, and pixel-bomb defense.
- [04_email_mimekit_mailkit_and_dkim.md](references/04_email_mimekit_mailkit_and_dkim.md):
  `MimeKit` `BodyBuilder`, inline `cid:` resources, bounded attachments,
  `DkimSigner` RSA/Ed25519 signing, `MailKit` async `SmtpClient` STARTTLS and
  `ImapClient` IDLE.
- [05_search_lucene_net.md](references/05_search_lucene_net.md):
  `Lucene.Net` 4.8 API, `IndexWriter`, analyzers, `StringField` vs `TextField`,
  `SearcherManager` NRT `try/finally`, bounded `MultiFieldQueryParser`, and
  safe shutdown ordering.
- [06_security_bounds_and_antipatterns.md](references/06_security_bounds_and_antipatterns.md):
  Decompression-bomb limits, attachment/MIME caps, header-injection defense,
  Lucene query DoS caps, and Bad-to-Good diffs.

## Common Task Playbooks

| Task | References to Open | Matching Example |
| --- | --- | --- |
| Extract structured text/tables from PDFs | `01`, `06` | `examples/pdfpig_pdfsharp_pipeline/` |
| Generate invoices, reports, or merged PDFs | `02`, `06` | `examples/pdfpig_pdfsharp_pipeline/` |
| Resize/convert untrusted user images safely | `03`, `06` | `examples/imagesharp_bounded_resize/` |
| Send DKIM-signed transactional email asynchronously | `04`, `06` | `examples/mimekit_dkim_async/` |
| Build embedded full-text search with NRT refresh | `05`, `06` | -- |
| Harden media/document pipelines against DoS | `06`, `03`, `01` | `examples/imagesharp_bounded_resize/` |

## Pre-Flight Checklist

- [ ] Target TFM is strictly `net8.0`, `net9.0`, or `net10.0`.
- [ ] `SixLabors.ImageSharp` split-license compliance reviewed before shipping.
- [ ] Untrusted PDFs check `%PDF-` header, max byte length, and max page count before full extraction.
- [ ] Untrusted images call `Image.IdentifyAsync` and reject oversized `Width`/`Height`/total pixels before `Image.LoadAsync`.
- [ ] `MemoryAllocatorOptions.MaximumPoolSizeMegabytes` configured on image processing hosts.
- [ ] All `Mutate` calls chain resize before filters/effects in a single pass.
- [ ] `MailKit` uses `SecureSocketOptions.StartTls` or `SslOnConnect` with credentials loaded from secret configuration.
- [ ] Outbound emails validate recipients via `MailboxAddress.TryParse`, set `MessageId`, and sign with DKIM where applicable.
- [ ] Attachment sizes/counts and MIME nesting depths are bounded on inbound parsing.
- [ ] `Lucene.Net` `SearcherManager` pairs `Acquire()` with `Release()` in `try/finally`, caps `topN` and query length, and disposes writer/manager/directory in order.
- [ ] Zero `System.Net.Mail.SmtpClient` or Windows-only `System.Drawing.Common` dependencies introduced.
- [ ] All services default to `internal sealed` with explicit `CancellationToken` and zero unflagged `null!`/`default!`/`!.`.

## Library & Capability Matrix

| Need | Primary Library | License | Native Deps | Notes |
| --- | --- | --- | --- | --- |
| Read / extract PDF | `PdfPig` | `Apache-2.0` | None | Read-only; text, words, bounding boxes, images |
| Generate / merge PDF | `PdfSharpCore` | `MIT` | None | Low-level `XGraphics`; pair custom font resolver on Linux |
| Decode / resize images | `SixLabors.ImageSharp` | Split (`Apache-2.0` / Commercial) | None | Check revenue threshold; cap pixel dimensions first |
| Build / parse MIME & DKIM | `MimeKit` | `MIT` | None | Standards-compliant MIME, S/MIME, PGP, DKIM |
| Send / read SMTP & IMAP | `MailKit` | `MIT` | None | Replaces `System.Net.Mail`; StartTLS / OAuth2 / IDLE |
| Embedded full-text search | `Lucene.Net` | `Apache-2.0` | None | Lucene 4.8 API; in-process `SearcherManager` NRT |

## Symptom-to-Fix Diagnostics

| Symptom | Likely Root Cause | Remediation |
| --- | --- | --- |
| Sudden OOM decoding small upload | Unchecked image/PDF decompression bomb | Run `Image.IdentifyAsync` / `%PDF-` + page caps first |
| Garbled fonts in Linux container PDF | Missing system font (`Arial`, etc.) | Bundle open-licensed TTF fonts via `IFontResolver` |
| `SmtpClient` auth rejected | Plaintext port `25` or legacy API | Switch to `MailKit` `StartTls` (`587`) + OAuth2/app secret |
| Slow Lucene query / heap spike | Leading `*` wildcard or huge `topN` | Disable leading wildcards; clamp `topN <= 500` |
| Locked Lucene index on restart | `IndexWriter` not disposed in order | Dispose `SearcherManager` -> `IndexWriter` -> `Analyzer` -> `FSDirectory` |

## Examples Index

See [examples/README.md](examples/README.md) for three standalone, original
MIT-licensed `.NET 8--10` skeletons:

- `examples/pdfpig_pdfsharp_pipeline/` -- `%PDF-` header validation, bounded
  `PdfPig` word extraction, and `PdfSharpCore` `MemoryStream` report builder.
- `examples/imagesharp_bounded_resize/` -- `IdentifyAsync` dimension gate,
  `MemoryAllocatorOptions` cap, single-pass `Mutate` resize, and WebP encode.
- `examples/mimekit_dkim_async/` -- `BodyBuilder` multipart email,
  `MailboxAddress.TryParse`, `DkimSigner`, and `MailKit` async STARTTLS sender.

## Conventions

- Use `[+]` for recommended patterns, `[ ]` for trade-offs, and `[-]` for
  anti-patterns.
- All examples are focused integration skeletons, not standalone buildable
  solutions; verify package versions and license compliance in the host repo.
