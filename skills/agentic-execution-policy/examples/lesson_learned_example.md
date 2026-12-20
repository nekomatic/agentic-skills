# Lesson: UTF-8 BOM Normalization Needed for Cross-Tool Markdown
Date: 2026-04-02
Task: batch-markdown-validation
Severity: medium

## What Happened
Six newly authored Markdown files passed local visual review but failed the
repository's deterministic encoding gate with `SKL009` (missing UTF-8 BOM).

## Root Cause
Default file-writer helpers emitted UTF-8 without BOM, and the encoding check
was run only at the end of the wave instead of right after creation.

## Resolution
Re-encoded the six files as `utf-8-sig` and verified `NonASCII=0` and
`BadCtrl=0` using a single batch validation script before finalizing.

## Prevention
- Save generated Markdown files with explicit `utf-8-sig` encoding.
- Run the deterministic validator immediately after each batch completes,
  before advancing to the next phase.
