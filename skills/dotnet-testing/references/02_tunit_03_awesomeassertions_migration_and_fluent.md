# `AwesomeAssertions` (Apache-2.0) vs `FluentAssertions` v8+

Provenance: Original `.NET 8/9/10` guidance reflecting the Apache-2.0 `AwesomeAssertions` community fork and commercial `FluentAssertions` v8+ licensing change.

## 1. License Decision Matrix

| Library | License | Commercial Use | Namespace |
| --- | --- | --- | --- |
| `AwesomeAssertions` | **Apache-2.0** | Free | `using AwesomeAssertions;` |
| `FluentAssertions` `v8+` | Commercial license (Xceed) | Paid license required for commercial use | `using FluentAssertions;` |
| `FluentAssertions` `v7.x` | Apache-2.0 | Free (pinned legacy line) | `using FluentAssertions;` |
| `TUnit.Assertions` | MIT | Free (built into `TUnit`) | `using TUnit.Assertions;` |
| `Shouldly` | BSD-2-Clause | Free | `using Shouldly;` |

## 2. Core `AwesomeAssertions` Idioms

`AwesomeAssertions` preserves familiar `.Should` fluent readability under Apache-2.0.

```csharp
using AwesomeAssertions;

internal sealed record InvoiceDto(Guid Id, decimal Total, DateTimeOffset IssuedAt, string Status);

internal sealed class InvoiceAssertionExamples
{
    public void VerifyInvoice(InvoiceDto actual, InvoiceDto expected)
    {
        actual.Should().NotBeNull();
        actual.Status.Should().Be("Paid");
        actual.Total.Should().BeGreaterThan(0m);

        actual.Should().BeEquivalentTo(expected, options => options
            .Excluding(x => x.Id)
            .Excluding(ctx => ctx.Path.EndsWith("At", StringComparison.Ordinal)));
    }

    public async Task VerifyAsyncFailure(Func<Task> act)
    {
        await act.Should()
            .ThrowAsync<InvalidOperationException>()
            .WithMessage("*insufficient balance*");
    }
}
```

## 3. Clean Migration Checklist (`FluentAssertions` -> `AwesomeAssertions`)

1. Swap `PackageReference` from `FluentAssertions` to `AwesomeAssertions` (pinned in `Directory.Packages.props`).
2. Replace `using FluentAssertions;` (and any `global using`) with `using AwesomeAssertions;`.
3. Update sub-namespaces such as `FluentAssertions.Execution` -> `AwesomeAssertions.Execution`.
4. Compile and run the full test suite to catch any minor version-specific method renames.
5. Check license scanners (`NuGet` license audit) to ensure no unlicensed `FluentAssertions` v8+ transitive reference remains.

## Checklist

- [+] Pin `AwesomeAssertions` explicitly in `Directory.Packages.props`.
- [+] Exclude volatile fields (`Id`, timestamps) explicitly inside `BeEquivalentTo`.
- [+] Include a clear `because` argument only when failure context is non-obvious.
- [-] Never upgrade `FluentAssertions` from `v7.x` to `v8+` without legal/commercial license approval.
