# Feature Spec: Bounded Upload Validation

- **SDD Tier**: Spec-Anchored
- **Status**: Approved (`GATE-1`)

## Vertical Slice P1: Reject Oversized and Disallowed Uploads
- **Given** a client sends `Content-Length` exceeding `10,485,760` bytes,
  **When** the upload header is validated,
  **Then** the service rejects the request before buffering payload bytes.
- **Given** a client sends an unapproved MIME type,
  **When** validation runs,
  **Then** the service returns a structured error omitting filesystem paths.

## Success Criteria
- `SC-001`: Exact cap (`10,485,760` bytes) accepted; `10,485,761` rejected.
- `SC-002`: Zero bytes buffered on rejected headers.
- `SC-003`: Error responses pass schema check with zero internal path leaks.
