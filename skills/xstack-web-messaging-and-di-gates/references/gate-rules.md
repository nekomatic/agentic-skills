# Cross-Stack Web APIs, Messaging & DI Gate Rules

Provenance:

and `dependency-injection-frameworks.md`.

| Rule ID | Severity | Condition Detected | Why It Matters | Remediation |
| --- | --- | --- | --- | --- |
| `XWM001` | `ERROR` | Celery config enables `pickle` in `accept_content`, `task_serializer`, or `result_serializer` | Arbitrary code execution (RCE) on compromised broker credentials or poisoned queues | Keep JSON-only `accept_content = ["json"]` ( Best Practice, Anti-Pattern) |
| `XWM002` | `ERROR` | JetStream `stream::Config` missing `max_bytes`/`max_age` or Celery config missing `task_soft_time_limit`/`task_time_limit` | Runaway producers exhaust disk; hung tasks wedge worker slots indefinitely | Bound stream retention + `duplicate_window`; set soft/hard Celery timeouts ( Best Practice, Best Practice, Anti-Pattern) |
| `XWM003` | `ERROR` | Service-locator call (`GetRequiredService`/`GetService`/`scope.get<`) inside non-adapter domain/service classes | Hides dependency graphs and pushes wiring failures to runtime | Inject explicit constructor parameters; limit locators to composition root/adapters ( Anti-Pattern) |
| `XWM004` | `ERROR` | `.NET` `BuildServiceProvider` omitting `ValidateOnBuild = true` or `ValidateScopes = true` | Allows missing registrations and captive dependencies (`Singleton` holding `Scoped`) into production | Enable both `ValidateOnBuild` and `ValidateScopes` ( Best Practice, Anti-Pattern) |
| `XWM005` | `ERROR` | Blocking synchronous call (`time.sleep`, `requests.`, `Thread.sleep`) inside FastAPI/Quarkus/Axum async handler | Stalls async event-loop worker threads and inflates tail latency | Use async drivers, `spawn_blocking`, and Quarkus `BlockingOperationControl` ( Best Practice, Anti-Pattern) |
| `XWM006` | `WARN` | `FastAPI(` instantiated without `lifespan=`, or `Depends` dependency generator containing multiple `yield` statements | Races pool init/cleanup or breaks deterministic per-request teardown | Pass `@asynccontextmanager lifespan=` and use single-`yield` dependencies ( Best Practice, Best Practice) |
| `XWM007` | `WARN` | Celery `task_acks_late = True` missing `max_retries` or `task_reject_on_worker_lost` | Unbounded retries or silent job loss on worker crashes | Cap `max_retries` and configure `task_reject_on_worker_lost = True` with idempotent tasks ( Best Practice) |
| `XWM008` | `WARN` | Manual DI scope (`BeginLifetimeScope`/`CreateScope`/`createScope`) missing `await using`/`using`/`close`, or `Scrutor` `Scan(` under `PublishAot=true` | Leaks DB/socket handles or breaks Native AOT trimming | Always dispose scopes asynchronously (LIFO); avoid reflection scanning in AOT builds ( Best Practice, Trade-Off, Anti-Pattern) |

## Configuration Options

`assets/xstack-web-messaging-and-di-gate-config.json` supports:

- `disabledRules`: Array of rule IDs (keep empty by default).

## Notes

- Scanner is strictly static and read-only; comment-only lines are skipped for line-level checks.
- All file paths in JSON output use forward slashes relative to `<target_dir>`.
