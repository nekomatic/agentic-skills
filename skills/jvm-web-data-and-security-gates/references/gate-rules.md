# JVM Web, Data & Security Gate Rules

Distilled from cross-source engineering best practices and official documentation.
and `data-migrations-and-serialization.md` (; zero verbatim
copy from LGPL `Hibernate ORM`).

| Rule ID | Severity | Condition Detected | Why It Matters | Remediation |
| --- | --- | --- | --- | --- |
| `JWD001` | `ERROR` | gRPC `InsecureChannelCredentials.create` or `.overrideAuthority(...)` | Transmits RPC traffic in plaintext and disables SAN hostname verification | Use `TlsChannelCredentials` with real CA trust ( Best Practice, Anti-Pattern) |
| `JWD002` | `ERROR` | Jackson `enableDefaultTyping` or `activateDefaultTyping` without `BasicPolymorphicTypeValidator` allowlist | Enables gadget-chain remote code execution (RCE) on untrusted JSON | Use closed `sealed` types, `@JsonSubTypes`, or strict `BasicPolymorphicTypeValidator` ( Best Practice, Anti-Pattern) |
| `JWD003` | `ERROR` | Spring Cloud Gateway `denyEmptyKey = false` / `deny-empty-key: false` | Fails open on missing tenant/user rate-limit keys | Keep `denyEmptyKey = true` (`403 FORBIDDEN`) ( Best Practice, Anti-Pattern) |
| `JWD004` | `ERROR` | `Flyway` `cleanDisabled = false` / `clean-disabled: false` or `.clean` call | Risks catastrophic production database schema deletion | Keep `cleanDisabled = true` and `validateOnMigrate = true` ( Best Practice, Anti-Pattern) |
| `JWD005` | `ERROR` | `spring.jpa.open-in-view=true` / `open-in-view: true` | Pins DB connections during HTTP serialization and masks N+1 queries | Set `spring.jpa.open-in-view=false` and use `@EntityGraph` ( Best Practice, Best Practice, Anti-Pattern) |
| `JWD006` | `WARN` | Per-request `new OkHttpClient` or `OkHttpClient.Builder` missing `callTimeout`/`readTimeout` | Exhausts sockets/threads or hangs indefinitely on stalled upstreams | Share one singleton `OkHttpClient` and derive variants via `newBuilder` ( Best Practice, Anti-Pattern) |
| `JWD007` | `WARN` | Netty `ByteBuf` processing missing `ReferenceCountUtil.release`, or `SslContextBuilder` omitting `TLSv1.3`/`TLSv1.2` | Leaks off-heap direct memory or risks TLS downgrade | Release `ByteBuf` in `try/finally` and pin `.protocols("TLSv1.3", "TLSv1.2")` ( Best Practice, Anti-Pattern) |
| `JWD008` | `WARN` | `HikariCP` `maximumPoolSize >= 50` / missing `leakDetectionThreshold`, or `@PreAuthorize` self-invocation via `this.` | Saturates DB `max_connections` under autoscaling; bypasses Spring AOP security proxy | Size pool conservatively (`max * replicas < DB max`); move `@PreAuthorize` to a separate bean ( Best Practice, Anti-Pattern) |

## Configuration Options

`assets/jvm-web-data-and-security-gate-config.json` supports:

- `disabledRules`: Array of rule IDs (keep empty by default).

## Notes

- Scanner is strictly static and read-only; comment-only lines are skipped for line-level checks.
- All file paths in JSON output use forward slashes relative to `<target_dir>`.
