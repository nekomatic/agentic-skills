# 06 - Security, DoS Bounds & Bad->Good Anti-Patterns

Every parser exposed to untrusted input is an attack surface for CPU exhaustion,
heap OOM, stack overflow, and memory corruption. Enforce the defenses below on
every text, binary, and template entry point.

## Contents

- [1. Recursion & Stack Depth (`MaxRecursionDepth`)](#1-recursion--stack-depth-maxrecursiondepth)
- [2. ReDoS & Nested `Try(...)` Backtracking](#2-redos--nested-try-backtracking)
- [3. Decompression Bombs (Chunked `ZLibStream`)](#3-decompression-bombs-chunked-zlibstream)
- [4. `BoundedStream` Wrapper for Third-Party Readers](#4-boundedstream-wrapper-for-third-party-readers)
- [5. Integer Overflow in Length-Prefixed Framing](#5-integer-overflow-in-length-prefixed-framing)
- [6. Runtime `Expression.Compile` & Side-Effecting Actions](#6-runtime-expressioncompile--side-effecting-actions)
- [7. FlatBuffers, Kaitai & Unbounded Memo Tables](#7-flatbuffers-kaitai--unbounded-memo-tables)

## 1. Recursion & Stack Depth (`MaxRecursionDepth`)

Uncaught `StackOverflowException` terminates the entire .NET process.

```csharp
// BAD: Unbounded recursive rule or AST visitor
// Expr Parse() => Match('(') ? Wrap(Parse()) : Atom();

// GOOD: Explicit depth counter + RuntimeHelpers.EnsureSufficientExecutionStack()
using System.Runtime.CompilerServices;

internal static void EnterDepth(ref int depth, int maxDepth)
{
    RuntimeHelpers.EnsureSufficientExecutionStack();
    if (++depth > maxDepth)
        throw new InvalidDataException($"Maximum nesting depth ({maxDepth}) exceeded.");
}
```

- **Parlot 2.0**: Set `[GenerateParser(nameof(TryParse), MaxRecursionDepth = 64)]`
  or `ParseContext.MaxRecursionDepth = 64` + `CancellationToken`.
- **Pidgin / Sprache / Superpower / CSLY**: Pre-scan delimiter/indentation depth
  before calling `Parse(...)`, and guard recursive AST visitors identically.

## 2. ReDoS & Nested `Try(...)` Backtracking

```csharp
// BAD: Catastrophic backtracking regex (exponential on "aaaaaaaa...!")
// var re = new Regex(@"^(a+)+$");

// GOOD: Guaranteed O(n) NonBacktracking source-generated regex
// [GeneratedRegex(@"^a+$", RegexOptions.NonBacktracking | RegexOptions.CultureInvariant)]

// BAD: Nested Try() wrapping recursive subtrees -> O(2^n) backtracking
// var bad = OneOf(Try(ParenExpr.Then(Char(';'))), Try(ParenExpr.Then(Char('?'))));

// GOOD: Left-factor shared prefix (LL(1))
// var good = ParenExpr.And(OneOf(Char(';'), Char('?')));
```

## 3. Decompression Bombs (Chunked `ZLibStream`)

`KaitaiStream.ProcessZlib` (`KaitaiStream.cs` L680-L708) strips zlib headers
manually without a min-length check and calls `ds.CopyTo(target)` on an
unbounded `MemoryStream`. A 10 KB bomb inflates to gigabytes.

```csharp
// BAD: Unbounded decompression
// using var ds = new DeflateStream(ms, CompressionMode.Decompress);
// using var target = new MemoryStream();
// ds.CopyTo(target);

// GOOD: Use BCL ZLibStream with chunked loop capping cumulative output & ratio
// (See examples/binary_framed_packet/BoundedZlib.cs for full reusable helper.)
```

Always cap **both** `maxCompressedBytes`, `maxOutputBytes`, and optionally
`maxExpansionRatio` (e.g., `100x`). `ZLibStream` validates RFC 1950 headers,
`FDICT`, and Adler-32 checksums automatically.

## 4. `BoundedStream` Wrapper for Third-Party Readers

Wrap non-seekable streams before passing them to `BinarySerializer`,
`KaitaiStream`, or custom binary readers so hostile wire lengths cannot drain
endless bytes:

```csharp
internal sealed class BoundedReadStream(Stream inner, long maxBytes) : Stream
{
    private long _totalRead;

    public override int Read(byte[] buffer, int offset, int count)
    {
        int read = inner.Read(buffer, offset, count);
        _totalRead = checked(_totalRead + read);
        if (_totalRead > maxBytes)
            throw new InvalidDataException($"Stream exceeded {maxBytes} bytes.");
        return read;
    }

    public override int Read(Span<byte> buffer)
    {
        int read = inner.Read(buffer);
        _totalRead = checked(_totalRead + read);
        if (_totalRead > maxBytes)
            throw new InvalidDataException($"Stream exceeded {maxBytes} bytes.");
        return read;
    }

    public override bool CanRead => inner.CanRead;
    public override bool CanSeek => false;
    public override bool CanWrite => false;
    public override long Length => throw new NotSupportedException();
    public override long Position { get => _totalRead; set => throw new NotSupportedException(); }
    public override void Flush() => throw new NotSupportedException();
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
}
```

## 5. Integer Overflow in Length-Prefixed Framing

```csharp
// BAD: If bodyLength == int.MaxValue - 4, total wraps negative and bypasses buffer check!
int badTotal = headerSize + bodyLength;
if (buffer.Length < badTotal) return false;

// GOOD: Validate bounds first, then compute with checked long math
if (bodyLength < 0 || bodyLength > maxBodyBytes)
    throw new InvalidDataException($"Invalid frame length: {bodyLength}.");
long total = checked(headerSize + (long)bodyLength);
if (buffer.Length < total) return false;
```

## 6. Runtime `Expression.Compile` & Side-Effecting Actions

- **Bad**: `Superpower` `IntCalc` `expr.Compile()`, `Sprache.Calc`, `Parlot 1.x`
  `.Compile()`, or `CSLY` `SimpleExpressionParser` computing `for (i=1; i<=n; i++)
  factorial *= i;` inside a postfix grammar action (`999999999!` hangs CPU and
  overflows `int`).
- **Good**: Emit immutable AST records during parse; evaluate separately with
  `checked` arithmetic, explicit domain caps (`0 <= n <= 20` for `long`
  factorial), and step budgets.

## 7. FlatBuffers, Kaitai & Unbounded Memo Tables

- **FlatBuffers**: Never skip `Verifier.VerifyBuffer` on untrusted bytes; guard
  `FlatBufferVerify.cs` L753 stride-4 union-vector bug with mixed-arm vector
  regression tests.
- **Parlot streaming**: Never leave `StreamParseOptions.MaxBufferedCharacters`
  at default `int.MaxValue`.
- **Packrat memos**: Avoid unbounded `Pegasus` `CacheKey` and `IronMeta`
  3-level `memo_table` on untrusted traffic.
- **Error redaction**: Strip default console listeners, cap collected error
  counts, and never echo raw untrusted input snippets into API responses.
