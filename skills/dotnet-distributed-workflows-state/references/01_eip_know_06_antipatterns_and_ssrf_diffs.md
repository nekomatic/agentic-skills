# 06. Distributed Systems Anti-Patterns & SSRF Diffs (.NET 8--10)

Concrete bad -> good fixes distilled from real static-analysis defects in
.

## 1. Dual-Write & Unconditional Ack on Exception (`Msg)

```diff
- db.Orders.Add(order);
- await db.SaveChangesAsync(ct);
- await bus.PublishAsync(new OrderPlaced(order.Id), ct); // Crash here = ghost order!
+ db.Orders.Add(order);
+ db.OutboxMessages.Add(OutboxMessage.Create(new OrderPlaced(order.Id), clock.GetUtcNow()));
+ await db.SaveChangesAsync(ct); // Atomic commit; relay publishes with retry + DLQ
```

```diff
  try { await handler.HandleAsync(msg, ct); }
- catch (Exception ex) { logger.LogError(ex, "Oops"); }
- await channel.BasicAckAsync(msg.DeliveryTag, false, ct); // Silent message loss!
+ catch (Exception ex)
+ {
+     logger.LogError("Message {MessageId} failed: {ErrorType}", msg.Id, ex.GetType().Name);
+     await channel.BasicNackAsync(msg.DeliveryTag, multiple: false, requeue: false, ct); // DLX
+ }
```

## 2. Raw Payload / Secret Header Logging (`Msg )

```diff
- logger.LogInformation("Headers: {@Headers} Body: {Body}", msg.Headers, msg.RawBody);
+ logger.LogInformation(
+     "Event {EventType} Id={MessageId} Trace={TraceId}",
+     msg.EventType, msg.Id, Activity.Current?.TraceId);
```

## 3. Open Proxy SSRF & Legacy `KnownNetworks` (`Yrp)

```diff
- // Accepts arbitrary destination URL from client query string!
- await forwarder.SendAsync(context, context.Request.Query["url"]!, client);
+ var host = context.Request.Query["target"].ToString();
+ if (!AllowedUpstreams.TryGetValue(host, out var baseUri))
+     return Results.BadRequest("Disallowed upstream target.");
+ await forwarder.SendAsync(context, baseUri.ToString(), client);
```

```diff
- options.KnownNetworks.Add(new IPNetwork(IPAddress.Parse("10.0.0.0"), 8)); // ASPDEPR005
+ options.KnownIPNetworks.Add(new System.Net.IPNetwork(IPAddress.Parse("10.0.0.0"), 8));
+ options.ForwardLimit = 1;
```

## 4. Unencrypted Keys, No-TLS Redis & Split-Brain Locks (`Yrp)

```diff
- builder.Services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo("/tmp/keys"));
+ builder.Services.AddDataProtection()
+     .SetApplicationName("orders-api")
+     .PersistKeysToStackExchangeRedis(mux, "dp-keys:orders")
+     .ProtectKeysWithCertificate(cert);
```

```diff
- await using var lk = await locker.AcquireLockAsync("payout");
- await RunPayoutAsync(ct); // GC pause can lose lease -> double payout!
+ await using var lk = await locker.AcquireLockAsync("payout", cancellationToken: ct);
+ using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct, lk.HandleLostToken);
+ await RunPayoutWithFencingTokenAsync(cts.Token);
```

## 5. Single-Node Rate Limit & In-Memory Sagas (`Msg, `Yrp )

- `[-]` Do NOT use `AddRateLimiter` alone when enforcing cluster-wide tenant
 quotas across `N` replicas (multiply bypass by `N`); use atomic Redis Lua.
- `[-]` Do NOT store saga correlation IDs or sequence counters in static
 `ConcurrentDictionary` fields; persist in DB/EF/Marten with concurrency tokens.
- `[-]` Do NOT hardcode `localhost:<port>` or run dev `.NET Aspire` `AppHost`
 as a production orchestrator -- see
 `aspire and modern C# engineering guidance`
 (`references/05-antipatterns-and-hygiene-diffs.md`).
