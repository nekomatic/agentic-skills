# JVM Messaging, Testing, Observability & AI Gate Rules

Distilled from cross-source engineering best practices and official documentation.
and `ksp-testing-compose-and-ai-mcp.md`.

| Rule ID | Severity | Condition Detected | Why It Matters | Remediation |
| --- | --- | --- | --- | --- |
| `JMT001` | `ERROR` | Kafka `enable.auto.commit=true` or `ENABLE_AUTO_COMMIT_CONFIG, true` | Timer-driven commits advance offsets before async writes finish, dropping records | Disable auto-commit and use manual `AckMode.RECORD`/`MANUAL` ( Best Practice, Anti-Pattern) |
| `JMT002` | `ERROR` | Temporal workflow (`@WorkflowInterface` / `Workflow.`) calling `System.currentTimeMillis`, `UUID.randomUUID`, `new Random`, or `Thread.sleep` | Breaks event-history replay (`NonDeterministicException`) | Use `Workflow.currentTimeMillis`, `Workflow.randomUUID`, `Workflow.sleep`, and Activities ( Best Practice, Anti-Pattern) |
| `JMT003` | `ERROR` | Kotlin `GlobalScope.launch` / `GlobalScope.async` (`GlobalCoroutineUsage`) | Leaks coroutines past caller cancellation and lifetime | Use structured `CoroutineScope` / supervisor scope ( Best Practice, Anti-Pattern) |
| `JMT004` | `ERROR` | KSP processor passing `Dependencies.ALL_FILES` | Forces full module invalidation on every edit, erasing incremental wins | Use `Dependencies(aggregating = false/true, sourceFile)` ( Best Practice, Anti-Pattern) |
| `JMT005` | `ERROR` | `Testcontainers` `.withReuse(true)` enabled in CI configs or shared test suites | Pollutes state across parallel/sequential CI runs | Restrict container reuse strictly to local developer inner loops ( Trade-Off) |
| `JMT006` | `WARN` | Kafka consumer missing `CooperativeStickyAssignor`, or `DefaultErrorHandler` missing `DeadLetterPublishingRecoverer` | Causes stop-the-world rebalances or stuck poison-message partitions | Enable `CooperativeStickyAssignor` and route poison pills to `-dlt` ( Best Practice, Best Practice) |
| `JMT007` | `WARN` | `CircuitBreakerConfig` omitting `slowCallRateThreshold`, or Pekko `restartWithBackoff` missing `.withLimit(` | Misses latency brownouts or creates infinite actor restart loops | Add `slowCallRateThreshold` and `.withLimit(maxRetries, range)` ( Best Practice, Best Practice) |
| `JMT008` | `WARN` | Library build dep on `opentelemetry-sdk`, hardcoded `Dispatchers.IO`/`Default` (`InjectDispatcher`), or `ChatClient.builder` missing `ObservationRegistry` | Locks libraries to one exporter, breaks deterministic `runTest`, or drops LLM tracing | Depend on `opentelemetry-api`, inject dispatchers, and wire `ObservationRegistry` ( Best Practice/Best Practice, Best Practice) |

## Configuration Options

`assets/jvm-messaging-testing-and-ai-gate-config.json` supports:

- `disabledRules`: Array of rule IDs (keep empty by default).

## Notes

- Scanner is strictly static and read-only; comment-only lines are skipped for line-level checks.
- All file paths in JSON output use forward slashes relative to `<target_dir>`.
