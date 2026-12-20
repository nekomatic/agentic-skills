# Worked Example: Before & After Technical Spec Rewrite

## Before (Mixed-Mode, Vague, Author-Centric)

> In this guide we explain why gRPC is fast, list every server flag, and ask
> that the service should handle oversized messages gracefully. Also note that
> utilization of certain optional auth packages may engender commercial license
> obligations before production deployment.

Problems: mixes Explanation + Reference + Requirement; uses vague "gracefully";
buries a legal notice inside dense passive prose.

## After (Separated, Testable, Plain-Language)

### Frontmatter (`how-to` page only)

```yaml
title: "Configure gRPC Message Size Limits"
quadrant: how-to
target_dotnet: "net8.0;net9.0;net10.0"
```

### Requirements (`EARS` + `RFC 2119`)

- **REQ-E01**: **IF** an inbound gRPC frame exceeds `4 MB`, **THEN** the server
  **MUST** abort the call with `StatusCode.ResourceExhausted`.
- **REQ-U01**: The API gateway **MUST** enforce HTTPS on all public endpoints.

### Layered License Summary (`ISO 24495-2` -- Flag for Human Legal Review)

| Package | License Type | Production Action |
| --- | --- | --- |
| `OpenIddict` | `Apache-2.0` (OSS) | Keep attribution notice |
| Optional commercial auth runtime | Commercial | Confirm license before production deploy |

*Note: Verify obligations with legal counsel before publishing binding terms.*
