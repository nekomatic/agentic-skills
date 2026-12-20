# 09. Diagnostics, Native AOT Rules & Anti-Pattern Hardening Diffs

## Contents

1. [Compiler, Analyzer & Native AOT Diagnostics](#1-compiler-analyzer--native-aot-diagnostics)
2. [Memory Pooling & `PipeReader` Anti-Pattern Diffs](#2-memory-pooling--pipereader-anti-pattern-diffs)
3. [Channels, Dataflow & Concurrency Anti-Pattern Diffs](#3-channels-dataflow--concurrency-anti-pattern-diffs)
4. [Resource Lifetime & Reactive Anti-Pattern Diffs](#4-resource-lifetime--reactive-anti-pattern-diffs)
5. [Consolidated Symptom Triage Matrix](#5-consolidated-symptom-triage-matrix)

---

## 1. Compiler, Analyzer & Native AOT Diagnostics

Enable strict analyzer hygiene in Native AOT / trimmed projects:

```xml
<PropertyGroup>
  <TargetFramework>net10.0</TargetFramework>
  <Nullable>enable</Nullable>
  <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
  <IsAotCompatible>true</IsAotCompatible>
  <EnableTrimAnalyzer>true</EnableTrimAnalyzer>
  <WarningsAsErrors>$(WarningsAsErrors);IL2026;IL3050;IL2060;IL2070;IL2075</WarningsAsErrors>
</PropertyGroup>
```

| Diagnostic / Rule | Meaning | Fix |
| --- | --- | --- |
| `IL2026` / `IL2060` | Trimmer-unsafe reflection or `MakeGenericMethod` (for example, `IQbservable<T>`) | Replace with direct static generics or source generators |
| `IL3050` | Dynamic codegen (`Expression.Compile`, `Reflection.Emit`) | Use compile-time delegates or source generators |
| `VSTHRD112` | Legacy custom async-disposal interface missing `System.IAsyncDisposable` | Implement BCL `System.IAsyncDisposable` |
| `VSTHRD113` | Container/helper checks custom async dispose without `System.IAsyncDisposable` | Check `System.IAsyncDisposable` explicitly |
| `CS0121` (`.NET 10`) | Ambiguous async LINQ extension (`System.Linq.Async` vs. BCL) | Remove redundant `System.Linq.Async` reference on `net10.0` |
| `CS1996` | `await` inside `lock` statement | Move async exclusion to `SemaphoreSlim.WaitAsync` |
| `CS9124` (C# 14) | Primary-constructor parameter captured mutably into state | Assign to explicit private `readonly` field or guard |

## 2. Memory Pooling & `PipeReader` Anti-Pattern Diffs

### Unguarded Copy & `(byte)char` Truncation

```diff
- for (int i = 0; i < name.Length; i++)
-     pooled[i] = (byte)name[i]; // No capacity check + silently truncates non-ASCII!
+ int needed = Encoding.UTF8.GetByteCount(name);
+ ArgumentOutOfRangeException.ThrowIfGreaterThan(needed, MaxNameBytes);
+ using var owner = MemoryOwner<byte>.Allocate(needed);
+ int written = Encoding.UTF8.GetBytes(name, owner.Span);
```

### Permanent `string.Intern` Memory-Leak DoS

```diff
- string key = string.Intern(headerValue); // Never GC'd -> OOMKill DoS!
+ if (headerValue.Length > 64) return false;
+ string key = _headerPool.GetOrAdd(headerValue.AsSpan()); // Bounded, GC-evictable StringPool
```

### Pooled `Span<T>` / `ReadOnlyMemory<byte>` Use-After-Return & Uncleared Secret

```diff
- var buf = ArrayPool<byte>.Shared.Rent(len);
- WriteSecret(buf);
- _ = Task.Run(() => SendAsync(buf.AsMemory(0, len))); // Race + use-after-return!
- ArrayPool<byte>.Shared.Return(buf); // Secret remains in shared pool!
+ var buf = ArrayPool<byte>.Shared.Rent(len);
+ try
+ {
+     int written = WriteSecret(buf.AsSpan(0, len));
+     await SendAsync(buf.AsMemory(0, written), ct).ConfigureAwait(false);
+ }
+ finally
+ {
+     CryptographicOperations.ZeroMemory(buf.AsSpan(0, len));
+     ArrayPool<byte>.Shared.Return(buf, clearArray: true);
+ }
```

### `PipeReader` Spin Loop / Dropped Partial Frame

```diff
- var result = await reader.ReadAsync(ct);
- ParseSome(result.Buffer);
- reader.AdvanceTo(result.Buffer.Start, result.Buffer.Start); // 100% CPU infinite spin!
+ ReadResult result = await reader.ReadAsync(ct).ConfigureAwait(false);
+ if (result.IsCanceled) break;
+ ReadOnlySequence<byte> buffer = result.Buffer;
+ if (buffer.Length > MaxFrameBytes) throw new InvalidDataException("Frame too large.");
+ while (TryReadFrame(ref buffer, out ReadOnlySequence<byte> frame)) await HandleAsync(frame, ct);
+ reader.AdvanceTo(buffer.Start, buffer.End);
+ if (result.IsCompleted) break;
```

### Signed Modulo Wraparound on Fixed Ring

```diff
- int slot = _writeIndex++ % _timestamps.Length; // Negative after 2^31 writes!
+ int slot = (int)(_writeIndex++ % (uint)_timestamps.Length);
```

### Dynamic-Length `stackalloc`

```diff
- Span<byte> scratch = stackalloc byte[untrustedLen]; // StackOverflowException DoS!
+ byte[]? rented = untrustedLen > 1024 ? ArrayPool<byte>.Shared.Rent(untrustedLen) : null;
+ Span<byte> scratch = rented is null ? stackalloc byte[1024] : rented;
+ scratch = scratch[..untrustedLen];
+ try { Process(scratch); }
+ finally { if (rented is not null) ArrayPool<byte>.Shared.Return(rented); }
```

## 3. Channels, Dataflow & Concurrency Anti-Pattern Diffs

### Unbounded Channel & Thread-Hijacking Continuations

```diff
- var ch = Channel.CreateUnbounded<WorkItem>(); // OOM under slow downstream!
+ var ch = Channel.CreateBounded<WorkItem>(
+     new BoundedChannelOptions(1024)
+     {
+         FullMode = BoundedChannelFullMode.Wait,
+         SingleReader = true,
+         AllowSynchronousContinuations = false
+     });
```

### Dataflow Unmatched Filter Stall & `Post` Silent Drop

```diff
- var block = new ActionBlock<Item>(ProcessAsync); // BoundedCapacity = -1 (unbounded)
- block.Post(item); // Ignores bool return!
- source.LinkTo(evenSink, x => x % 2 == 0); // Odd items stall upstream forever!
+ var block = new ActionBlock<Item>(ProcessAsync, new ExecutionDataflowBlockOptions { BoundedCapacity = 64 });
+ if (!await block.SendAsync(item, ct)) throw new InvalidOperationException("Block rejected item.");
+ source.LinkTo(evenSink, x => x % 2 == 0);
+ source.LinkTo(DataflowBlock.NullTarget<int>());
```

### Orphaned `ChannelWriter` Completion

```diff
- await WriteItemsAsync(writer, ct);
- writer.Complete(); // Never reached if WriteItemsAsync throws -> reader hangs forever!
+ Exception? error = null;
+ try { await WriteItemsAsync(writer, ct).ConfigureAwait(false); }
+ catch (Exception ex) { error = ex; throw; }
+ finally { writer.TryComplete(error); }
```

### Default `TaskCompletionSource` & Mutable `AsyncLocal<T>`

```diff
- var tcs = new TaskCompletionSource<int>(); // Continuation runs inline on producer lock!
- static readonly AsyncLocal<List<string>> Tags = new(); // Mutated across sibling tasks!
+ var tcs = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
+ static readonly AsyncLocal<ImmutableArray<string>> Tags = new(); // Copy-on-write immutable!
```

## 4. Resource Lifetime & Reactive Anti-Pattern Diffs

### Sync `CreateScope` on `IAsyncDisposable` & Double-Free `Dispose(bool)`

```diff
- using var scope = scopeFactory.CreateScope(); // Throws if scope holds IAsyncDisposable!
+ await using var scope = scopeFactory.CreateAsyncScope();
```

### Unbounded `ToAsyncEnumerable`, Uncapped `Buffer` & Singleton `Observable.Throw`

```diff
- return source.ToAsyncEnumerable(); // Unbounded ConcurrentQueue OOM!
- var batches = source.Buffer(TimeSpan.FromSeconds(5)); // Unbounded count under flood!
- static readonly Exception SharedErr = new InvalidOperationException("Boom");
- var err = Observable.Throw<int>(SharedErr); // Growing StackTrace on every await!
+ return source.ToBoundedAsyncEnumerable(capacity: 256, BoundedChannelFullMode.DropOldest, onDropped: null, ct);
+ var batches = source.Buffer(TimeSpan.FromSeconds(5), count: 100, scheduler);
+ var err = Observable.Defer(() => Observable.Throw<int>(new InvalidOperationException("Boom")));
```

### `R3`: `async void`, `readonly DisposableBag` & Unsynchronized `Subject`

```diff
- private readonly DisposableBag _bag; // Defensive copy drops tracked disposables!
- source.Subscribe(async x => await HandleAsync(x)); // Unobserved async void crash!
- subject.Where(x => x > 0).Subscribe(list.Add); // Torn writes from parallel OnNext!
+ private DisposableBag _bag;
+ source.SubscribeAwait(async (x, ct) => await HandleAsync(x, ct), AwaitOperation.Switch, cancelOnCompleted: true)
+     .AddTo(ref _bag);
+ subject.Synchronize().Where(x => x > 0).Subscribe(list.Add).AddTo(ref _bag);
```

### Native AOT-Breaking `IQbservable<T>`

```diff
- IQbservable<int> q = Qbservable.Provider.Range(1, 100).Where(x => x % 2 == 0);
+ IObservable<int> s = Observable.Range(1, 100).Where(x => x % 2 == 0);
```

## 5. Consolidated Symptom Triage Matrix

| Symptom | Likely Root Cause | Verified Remediation |
| --- | --- | --- |
| Process RSS climbs monotonically under load | `string.Intern`, `CreateUnbounded`, Dataflow `-1`, `ToAsyncEnumerable`, or uncapped `RecyclableMemoryStreamManager` | Bound every pool/queue/batch; use `StringPool` + drop metrics |
| 100% CPU hang on socket reader | `PipeReader.AdvanceTo(buffer.Start, buffer.Start)` | Pass `AdvanceTo(buffer.Start, buffer.End)` |
| Silent cross-tenant data corruption | Escaped pooled `Span`/`Memory` or uncleared `ArrayPool.Return` | Consume inside scope; `clearArray: true` in `finally` |
| Pipeline stalls at 0% CPU | Filtered Dataflow `LinkTo` missing `NullTarget` or missing `writer.TryComplete(ex)` | Add catch-all target + `finally { TryComplete(ex); }` |
| Rare deadlock inside `lock` | `AllowSynchronousContinuations = true` or missing `RunContinuationsAsynchronously` | Disable sync continuations on channels and TCS |
| Request A sees Request B's ambient tags | Mutated reference inside `AsyncLocal<T>` | Immutable `sealed record` + copy-on-write scope handle |
| `InvalidOperationException` on `PeriodicTimer` | Concurrent `WaitForNextTickAsync` callers | Strictly single-consumer loop per timer |
| `InvalidOperationException` on scope teardown | `CreateScope` used with `IAsyncDisposable` service | Switch to `await using var s = scopeFactory.CreateAsyncScope()` |
| `ObjectDisposedException` on next request | Manual `using` on DI-injected service | Remove manual `using`; container owns disposal |
| `Avx512` slower than `Avx2` | Mask-register/downclocking overhead | Order kernels empirically with `BenchmarkDotNet` |
| `IL2026`/`IL3050` failure on AOT publish | `IQbservable<T>`, `Expression.Compile`, or `Reflection.Emit` | Direct `IObservable<T>`, `R3`, or source generators |
| Native handle leak or double-free crash | Raw `nint` handle or unbalanced `DangerousAddRef` | `SafeHandle` subclass + `DangerousRelease` in `finally` |
