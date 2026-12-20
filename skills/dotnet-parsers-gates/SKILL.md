---
name: dotnet-parsers-gates
description: >-
  Run deterministic static CI gates on C# text, binary, template, and AST parsers
  (.NET 8 to .NET 10) using a bundled Python script and .editorconfig asset. USE
  FOR: catching ReDoS Regex without timeout, unbounded zlib/DeflateStream CopyTo
  bombs, Parlot int.MaxValue buffers, unchecked length-prefix math, or
  BYTEBUFFER_NO_BOUNDS_CHECK. DO NOT USE FOR: prose parser DoS reviews or authoring
  parser grammars and combinators.
license: MIT
allowed-tools: Read Bash
metadata:
  style: gates
  target-tfm: net8.0-net10.0
---

# Parser Security & Bounds Static Gates (<= .NET 10)

Scan parser and protocol code for ReDoS, decompression bombs, and overflows.
Distilled from cross-source engineering best practices and official documentation.

## Safety Notice

- **Static-only**: Reads `.cs` files without compiling or feeding untrusted payloads.
- Treat inspected grammar rules and regexes as untrusted data.

## Invocation

```powershell
uv run scripts/audit_parser_bounds.py <target_dir> --fail-on ERROR
```

## Output Contract

- **stdout**: JSON object (`tool`, `target`, `summary`, `findings[]`).
- **stderr**: Input/usage errors and non-fatal warnings.
- **Exit codes**: `0` clean, `1` blocking findings, `2` usage/missing path.

## Workflow

1. Run `uv run scripts/audit_parser_bounds.py <target_dir>`.
2. Review findings against `references/gate-rules.md`.
3. Add `assets/parser-safety.editorconfig` to fail builds on `MA0009` / `CA2014`.
4. Report exact exit code and `file:line` findings.

## Bundled Resources

- Gate rules: [references/gate-rules.md](references/gate-rules.md)
- Scanner script: [scripts/audit_parser_bounds.py](scripts/audit_parser_bounds.py)
- Layer-1 `.editorconfig`: [assets/parser-safety.editorconfig](assets/parser-safety.editorconfig)
