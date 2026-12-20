# Implementation Plan: Bounded Upload Validation

- **Status**: Approved (`GATE-2`) | **Analyze Verdict**: Zero CRITICAL conflicts
- **START_HEAD**: `abc1234` (isolated branch)

### Task 1: Add pure header validator
- **Owns**: `src/upload/validator.py`, `tests/upload/test_validator.py`
- **Consumes**: `UploadHeader(content_length_bytes: int, content_type: str)`
- **Produces**: `ValidationResult(ok: bool, error_code: str | None, message: str)`
- **Review Focus**:
  1. Negative or zero length rejected cleanly.
  2. Exact boundary (`max`) accepted; `max + 1` rejected.
  3. Integer overflow avoided when summing chunk sizes.
  4. Missing or spoofed content type rejected against allowlist.
  5. Returned error messages omit internal filesystem paths.

### Task 2: Wire validator before stream buffering
- **Owns**: `src/upload/handler.py`, `tests/upload/test_handler.py`
- **Consumes**: `ValidationResult` from Task 1
- **Produces**: HTTP `413` (oversized) or `415` (bad media type) JSON body
- **Review Focus**:
  1. Rejected requests read zero payload bytes.
  2. Valid uploads preserve existing response schema.
  3. Content-Type header parameters (charset) parsed safely.
  4. Concurrent uploads share zero mutable validator state.
  5. Integration test asserts zero temp files leaked on reject.
