# 06. Observability & Testing Anti-Patterns & Diffs (.NET 8--10)

## Anti-Pattern Catalog

| ID | Domain | Anti-Pattern | Failure Mode | Replace With |
| --- | --- | --- | --- | --- |
| Anti-Pattern | Obs | `AlwaysOnSampler` in prod | Runaway APM/OTLP ingest bills, exporter saturation, oversized PII surface | `ParentBasedSampler` (`01-opentelemetry-and-finops-sampling.md`) |
| Anti-Pattern | Obs | Plaintext `http://` OTLP or token/PII span tags | Credentials/PII sniffed in transit and stored in trace indexes | TLS/mTLS OTLP + `RecordException = false` (`01-opentelemetry-and-finops-sampling.md`) |
| Anti-Pattern | Obs | Single `/healthz` probing DB on liveness | Transient DB blip triggers cluster-wide pod restart storm | Separate `/healthz/live` vs. `/healthz/ready` (`02-health-probes-and-graceful-shutdown.md`) |
| Anti-Pattern | Obs | Global `EnableForHttps = true` on secret responses | `BREACH`/`CRIME` side-channel secret extraction over HTTPS | `EnableForHttps = false` default (`02-health-probes-and-graceful-shutdown.md`) |
| Anti-Pattern | Obs | Hard-kill shutdown (no `ShutdownTimeout`/`preStop`) | Rollout `502`/`503` spikes, severed writes, client retry storms | `preStop` + `ShutdownTimeout` + grace period (`02-health-probes-and-graceful-shutdown.md`) |
| Anti-Pattern | Test | `EF Core InMemory` as sole DB integration test | Ignores FKs, unique indexes, transactions, RLS, SQL dialect | Pinned `Testcontainers` + `WebApplicationFactory` (`03-testcontainers-and-webapplicationfactory.md`) |
| Anti-Pattern | Test | `DateTime.UtcNow` + `Task.Delay` in unit tests | Slow CI suites and random load-induced flakes | `TimeProvider` + `FakeTimeProvider` (`04-faketimeprovider-and-chicago-tdd.md`) |
| Anti-Pattern | Test | Mocking `HttpClient` internals / skipping middleware | Misses routing, `[Authorize]`, CORS, JSON binding, headers | Stub `HttpMessageHandler` + `WebApplicationFactory` (`03-`, `04-`) |
| Anti-Pattern | Test | Prose-only architecture docs | Silent layer erosion over time | `ArchUnitNET` in `dotnet test` (`05-london-bdd-pbt-mutation-and-archunit.md`) |
| Anti-Pattern | Test | Over-mocked domain tests & mixed TDD schools | Shatters on refactor; false green on mock drift; conflicting rules | `Chicago` default; isolate `London` (`04-`, `05-`) |

## Concrete Bad -> Good Diffs

### 1. AlwaysOnSampler & Plaintext OTLP

```diff
- builder.Services.AddOpenTelemetry().WithTracing(t => t
-     .SetSampler(new AlwaysOnSampler())
-     .AddAspNetCoreInstrumentation(o => o.RecordException = true)
-     .AddOtlpExporter(o => o.Endpoint = new Uri("http://collector:4317")));
+ builder.Services.AddOpenTelemetry().WithTracing(t => t
+     .SetSampler(new ParentBasedSampler(new TraceIdRatioBasedSampler(sampleRatio)))
+     .AddAspNetCoreInstrumentation(o => o.RecordException = false)
+     .AddOtlpExporter(o => o.Endpoint = new Uri(httpsOtlpEndpoint)));
```

### 2. Skipping Middleware vs. Real HTTP Pipeline

```diff
- var controller = new OrdersController(fakeRepo);
- var result = await controller.DeleteAsync(otherUsersOrderId, ct); // Skips [Authorize]!
+ using var client = factory.CreateUserClient("user-a");
+ using var resp = await client.DeleteAsync($"/api/orders/{userBOrderId}");
+ Assert.Equal(HttpStatusCode.Forbidden, resp.StatusCode);
```

### 3. Over-Mocked Internal Domain Policy

```diff
- var policy = Substitute.For<IDiscountPolicy>();
- policy.Calculate(100m, Tier.Gold).Returns(20m);
- var calc = new OrderCalculator(policy);
- Assert.Equal(80m, calc.Total(100m, Tier.Gold));
- policy.Received(1).Calculate(100m, Tier.Gold); // Brittle, tests the mock!
+ var calc = new OrderCalculator(new TierDiscountPolicy());
+ Assert.Equal(80m, calc.Total(100m, Tier.Gold)); // Exercises real rule!
```

### 4. Global BREACH-Unsafe Compression

```diff
- builder.Services.AddResponseCompression(o => o.EnableForHttps = true);
+ builder.Services.AddResponseCompression(o => o.EnableForHttps = false);
```

## Triage Checklist

- [ ] Search `AlwaysOnSampler`, `http://.*4317`, and `RecordException = true`.
- [ ] Search `UseInMemoryDatabase`, `Task.Delay(`, and `DateTime.UtcNow` inside `*.Tests/`.
- [ ] Confirm K8s `livenessProbe` targets `/healthz/live` (zero external dependencies).
- [ ] Confirm zero mixed `Chicago` / `London` guidance inside the same test project.

### 5. `zero-shortcut check` Code Shortcuts & Commercial Assertions License Trap

```diff
- [Fact(Skip = "Flaky after refactor")] // Reward-hacking shortcut hides regressions!
- public async Task Process_Works() { await Task.Delay(500); }
+ [Test] // TUnit (or [Fact] in xUnit v3) with deterministic clock & zero Skip
+ public async Task Process_Works() { clock.Advance(TimeSpan.FromSeconds(1)); }
```

- `[-]` Avoid upgrading blindly to commercial **`FluentAssertions` v8+**
 without license approval; migrate to **`AwesomeAssertions`** (Apache-2.0) or
 `Shouldly`.
- `[-]` Reject empty `catch {}`, `#pragma warning disable` around failing
 tests, or `Stopwatch` benchmarks run in `Debug` mode.
