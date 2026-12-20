# Security, Decompression & Memory Bounds (.NET 8--10)

## Contents

- [1. Default Safety Ceiling Table](#1-default-safety-ceiling-table)
- [2. Bad-to-Good Hardening Diffs](#2-bad-to-good-hardening-diffs)
- [3. Review Checklist](#3-review-checklist)

## 1. Default Safety Ceiling Table

| Surface | Recommended Default Cap | Attack / Failure Mitigated |
| --- | --- | --- |
| PDF upload size | `<= 25 MiB` (streamed) | Disk/memory exhaustion |
| PDF page count | `<= 200` pages | CPU/RAM parsing amplification |
| Image dimensions | `<= 8192 x 8192`, `<= 25M` px | Decompression / pixel bomb |
| Image pool memory | `<= 64--128 MiB` | Container OOM kill |
| Email attachments | Count `<= 10`, total `<= 10 MiB` | SMTP relay abuse / RAM spike |
| Search query text | `<= 256` chars, no leading `*` | ReDoS / term-dict scan DoS |
| Search `topN` | `<= 500` results per call | Heap spike / pagination DoS |

## 2. Bad-to-Good Hardening Diffs

```diff
- // [-] Decodes arbitrary pixel bomb straight into RAM
- using var img = await Image.LoadAsync(uploadStream);
+ // [+] Pre-flight header check + bounded MemoryAllocator + CancellationToken
+ ImageInfo info = await Image.IdentifyAsync(uploadStream, ct);
+ if ((long)info.Width * info.Height > 25_000_000) throw new InvalidOperationException("Image too large.");
+ uploadStream.Position = 0;
+ using var img = await Image.LoadAsync(boundedConfig, uploadStream, ct);
```

```diff
- // [-] Plaintext SMTP + deprecated System.Net.Mail
- using var client = new System.Net.Mail.SmtpClient("smtp.example.com", 25);
+ // [+] MailKit StartTls + CancellationToken + secret-store credentials
+ using var client = new MailKit.Net.Smtp.SmtpClient();
+ await client.ConnectAsync(host, 587, SecureSocketOptions.StartTls, ct);
```

```diff
- // [-] Unbounded Lucene query & leading wildcard scan
- var q = parser.Parse(userQuery);
- var hits = searcher.Search(q, page * pageSize);
+ // [+] Bounded length, escaped syntax, leading wildcard disabled, clamped topN
+ parser.AllowLeadingWildcard = false;
+ var q = parser.Parse(QueryParserBase.Escape(userQuery[..Math.Min(userQuery.Length, 256)]));
+ var hits = searcher.Search(q, Math.Clamp(page * pageSize, 1, 500));
```

## 3. Review Checklist

- `[+]` Strip EXIF/metadata on user-uploaded images unless explicitly required.
- `[+]` Reject files failing magic-byte validation (`%PDF-`, valid image header).
- `[+]` Never trust client-supplied filenames when writing attachments or extracts; use generated IDs.
- `[+]` Keep `ImageSharp` split-license verification documented in repo compliance notes.
