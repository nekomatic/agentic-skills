# Windows NTFS Path Containment & Box-Padding DoS Caps

## Hardened Cross-Platform Path Containment

Simple string prefix checks (`resolved.startswith(root)`) fail against sibling
prefixes (`/repo` vs `/repo-secrets`), symlinks, and Windows NTFS edge cases.
Validate every path before opening any file:

1. Reject null bytes (`\0`).
2. Expand `~/` universally; expand `~\` **only on Windows** (POSIX allows
   literal backslashes in filenames).
3. On Windows NTFS, reject:
   - Alternate Data Streams (`:` anywhere past the drive prefix `C:`).
   - Reserved device names (`CON`, `PRN`, `AUX`, `NUL`, `COM1--COM9`,
     `LPT1--LPT9`, with or without extensions such as `NUL.txt`).
   - Trailing dots or spaces on any path segment (`file.txt.` / `dir `).
   - Unapproved UNC network paths (`\\server\share` -- also mitigates NTLM/SMB
     credential leaks).
4. Resolve symlinks via canonical `realpath`, then compare with separator
   boundary: `resolved == root or resolved.startswith(root + sep)`.

## Linearly Bounded Output-Box Formatting

Unbounded padding inside ASCII/Unicode diagnostic boxes creates an **`O(N^2)`
DoS amplification** (a single 60 KB line can expand to 400M characters and OOM
an MCP server). Always clamp both axes before allocating padding:

```text
const MAX_BOX_TEXT_WIDTH = 100
const MAX_BOX_ROWS       = 1000

function renderSafeBox(lines):
  clippedRows = lines.take(MAX_BOX_ROWS)
  wrapped     = wrapLines(clippedRows, MAX_BOX_TEXT_WIDTH)
  if lines.length > MAX_BOX_ROWS: append("[truncated]")
  return frame(wrapped, width=min(maxLen(wrapped), MAX_BOX_TEXT_WIDTH))
```

## Checklist

- [+] Canonical `realpath` + separator-boundary check after symlink resolution.
- [+] NTFS ADS colons, reserved device names, trailing dots/spaces, and unapproved UNC paths rejected.
- [+] `~\` expanded strictly on Windows.
- [+] Box renderers clamped to `MAX_BOX_TEXT_WIDTH = 100` and `MAX_BOX_ROWS = 1000`.
- [-] Never trust raw `path.startswith(root)` without separator normalization.
