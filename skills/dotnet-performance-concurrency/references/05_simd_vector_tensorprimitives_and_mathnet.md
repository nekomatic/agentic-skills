# 05. CPU SIMD (`TensorPrimitives`, `Vector128/256/512`) & `MathNet.Numerics`

## Contents

1. [SIMD Escalation Ladder](#1-simd-escalation-ladder)
2. [`TensorPrimitives` & `SearchValues<T>` Fast Paths](#2-tensorprimitives--searchvaluest-fast-paths)
3. [Portable `Vector128<T>` / `Vector256<T>` / `Vector512<T>` Loops](#3-portable-vector128t--vector256t--vector512t-loops)
4. [Runtime ISA Dispatch, `[SkipLocalsInit]` & Padding Invariants](#4-runtime-isa-dispatch-skiplocalsinit--padding-invariants)
5. [`MathNet.Numerics`: Linear Algebra, Decompositions, Stats, FFT & Fitting](#5-mathnetnumerics-linear-algebra-decompositions-stats-fft--fitting)
6. [`MathNet.Numerics` Allocation Reuse & Native Provider Caveats](#6-mathnetnumerics-allocation-reuse--native-provider-caveats)
7. [Verification Checklist](#7-verification-checklist)

---

## 1. SIMD Escalation Ladder

Start at the highest portable abstraction that meets your `BenchmarkDotNet`
budget before dropping to CPU-specific intrinsics:

1. **`SearchValues<T>`** (`System.Buffers`, `.NET 8+` char/byte, `.NET 9+`
   multi-string): vectorized delimiter and literal search.
2. **`TensorPrimitives`** (`System.Numerics.Tensors`, `.NET 9+` ~200 ops):
   dot product, cosine similarity, softmax, sum, min/max, norm over spans.
3. **`Vector<T>` / `Vector128<T>` / `Vector256<T>` / `Vector512<T>`**
   (`System.Runtime.Intrinsics`): portable cross-architecture kernels (x64,
   ARM64, WASM) with explicit scalar tail.
4. **Architecture-specific dispatch** (`Avx512BW`, `Avx2`, `AdvSimd`, `Sse2`):
   only for profiled library kernels with cross-arch CI verification.

## 2. `TensorPrimitives` & `SearchValues<T>` Fast Paths

```csharp
using System.Buffers;
using System.Numerics.Tensors;

internal static class PortableSimdHelpers
{
    private static readonly SearchValues<char> CsvDelimiters = SearchValues.Create([',', '\r', '\n', '"']);
    private static readonly SearchValues<string> SensitiveTokens =
        SearchValues.Create(["bearer ", "password=", "api-key"], StringComparison.OrdinalIgnoreCase);

    internal static float Cosine(ReadOnlySpan<float> left, ReadOnlySpan<float> right) =>
        TensorPrimitives.CosineSimilarity(left, right);

    internal static float Dot(ReadOnlySpan<float> left, ReadOnlySpan<float> right) =>
        TensorPrimitives.Dot(left, right);

    internal static int FindNextDelimiter(ReadOnlySpan<char> line) =>
        line.IndexOfAny(CsvDelimiters);

    internal static bool ContainsSensitiveToken(ReadOnlySpan<char> text) =>
        text.ContainsAny(SensitiveTokens);
}
```

Cache `SearchValues<T>` instances in `static readonly` fields so needle
analysis happens once.

## 3. Portable `Vector128<T>` / `Vector256<T>` / `Vector512<T>` Loops

Always gate vector execution on `IsHardwareAccelerated` and finish leftover
elements (`data.Length % VectorWidth`) with a scalar tail loop.

```csharp
using System.Numerics;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;

internal static class PortableVectorCounters
{
    internal static int CountByte(ReadOnlySpan<byte> data, byte target)
    {
        int count = 0;
        int i = 0;

        if (Vector128.IsHardwareAccelerated && data.Length >= Vector128<byte>.Count)
        {
            Vector128<byte> needle = Vector128.Create(target);
            int limit = data.Length - Vector128<byte>.Count;
            ref byte start = ref MemoryMarshal.GetReference(data);

            for (; i <= limit; i += Vector128<byte>.Count)
            {
                Vector128<byte> chunk = Vector128.LoadUnsafe(ref start, (nuint)i);
                uint mask = Vector128.Equals(chunk, needle).ExtractMostSignificantBits();
                count += BitOperations.PopCount(mask);
            }
        }

        for (; i < data.Length; i++)
        {
            if (data[i] == target)
            {
                count++;
            }
        }

        return count;
    }
}
```

## 4. Runtime ISA Dispatch, `[SkipLocalsInit]` & Padding Invariants

High-performance CSV/codec libraries (for example, `Sep`, MIT,
`IsTrimmable=true`, `IsAotCompatible=true`) select kernels dynamically at startup
based on `IsSupported` flags (`Avx512BW`, `Avx2`, `Vector256`, `AdvSimd`, `Sse2`,
`Vector128`, portable `IndexOfAny`):

- **Order kernels empirically** with `BenchmarkDotNet` -- wider registers
  (`Avx512`) are not universally faster than `2x256` on every CPU due to
  mask-register codegen or frequency downclocking.
- **Always return a safe portable fallback** (`selected ?? new PortableScanner()`).
  Never use null-forgiving assumptions when selecting a kernel.
- **`[SkipLocalsInit]`**: skips zero-initializing stack buffers. Only apply
  when static proof guarantees every byte read is written first.
- **`[MethodImpl(MethodImplOptions.AggressiveOptimization)]`**: bypasses Tier-0
  JIT warmup on proven hot loops.
- **`Unsafe.IsAddressLessThan` + padding**: validate buffer tail padding
  explicitly so wide vector loads never read past logical buffer boundaries, and
  never combine unsafe pointer loops with unverified caller offsets.

```csharp
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.Arm;
using System.Runtime.Intrinsics.X86;

internal interface ILineScanner
{
    int FindDelimiter(ReadOnlySpan<byte> data, byte delimiter);
}

internal sealed class PortableScanner : ILineScanner
{
    public int FindDelimiter(ReadOnlySpan<byte> data, byte delimiter) => data.IndexOf(delimiter);
}

internal sealed class Vector256Scanner : ILineScanner
{
    public int FindDelimiter(ReadOnlySpan<byte> data, byte delimiter) => data.IndexOf(delimiter);
}

internal static class ScannerFactory
{
    internal static ILineScanner SelectBest()
    {
        ILineScanner? selected = null;
        if (Avx2.IsSupported || Vector256.IsHardwareAccelerated)
        {
            selected = new Vector256Scanner();
        }
        else if (AdvSimd.IsSupported || Sse2.IsSupported || Vector128.IsHardwareAccelerated)
        {
            selected = new PortableScanner();
        }

        return selected ?? new PortableScanner();
    }
}
```

## 5. `MathNet.Numerics`: Linear Algebra, Decompositions, Stats, FFT & Fitting

`MathNet.Numerics` (MIT) provides managed `.NET 8/9/10` numerical computing
(plus F# bindings via `MathNet.Numerics.FSharp`).

### Linear Algebra & Solving Systems (`Ax = b`)

- Use `Matrix<double>.Build` and `Vector<double>.Build` factory methods.
- Prefer **sparse** builders (`Matrix<double>.Build.Sparse`) when matrices are
  mostly zeros (graph adjacency, FEM).
- Check `matrix.ConditionNumber()` before trusting solves on ill-conditioned
  systems.
- Choose the decomposition to match the matrix:
  - **LU**: general square non-singular systems.
  - **QR**: overdetermined least-squares systems.
  - **SVD**: rank-deficient or ill-conditioned systems (`svd.Rank`, `svd.S`).

```csharp
using MathNet.Numerics.LinearAlgebra;

internal static class LinearSystemSolver
{
    internal static Vector<double> SolveLeastSquares(
        double[,] coefficients,
        double[] rhs)
    {
        Matrix<double> a = Matrix<double>.Build.DenseOfArray(coefficients);
        Vector<double> b = Vector<double>.Build.Dense(rhs);
        return a.QR().Solve(b);
    }
}
```

### Statistics, Distributions, Interpolation, Curve Fitting, FFT & RNGs

- **Descriptive statistics** (`MathNet.Numerics.Statistics`): `Mean()`,
  `Median()`, `Variance()`, `StandardDeviation()`, `PopulationVariance()`,
  `Percentile(90)`, `LowerQuartile()`, `UpperQuartile()`, `InterquartileRange()`,
  and `Correlation.Pearson(x, y)`.
- **Probability distributions** (`MathNet.Numerics.Distributions`): `Normal`,
  `ContinuousUniform`, `Poisson`, `Exponential`, `Binomial` (`Sample()`,
  `Samples(buffer)`, `CumulativeDistribution`, `Density`, `Probability`).
- **Interpolation & fitting** (`MathNet.Numerics.Interpolation`, `Fit`,
  `GoodnessOfFit`): `Interpolate.Linear`, `Interpolate.CubicSpline`,
  `Fit.Line`, `Fit.Polynomial` (avoids manually forming unstable normal
  equations), and `GoodnessOfFit.RSquared`.
- **FFT** (`MathNet.Numerics.IntegralTransforms.Fourier`): `Fourier.Forward` /
  `Fourier.Inverse` over `Complex32[]` or `Complex[]` in-place buffers.
- **RNGs** (`MathNet.Numerics.Random`): seed `MersenneTwister(seed)` or
  `Xoshiro256StarStar(seed)` for deterministic tests; use
  `SystemRandomSource.Default` for thread-safe production sampling.

## 6. `MathNet.Numerics` Allocation Reuse & Native Provider Caveats

- **Reuse matrix/vector buffers in loops**: operator overloads (`a * b`, `a + b`)
  allocate a new matrix on every call. In hot loops, pre-allocate destination
  matrices and call in-place overloads such as `a.Multiply(b, result)`.
- **Native providers (`MathNet.Numerics.Providers.MKL` / OpenBLAS)**: calling
  `Control.UseNativeMKL()` at startup can accelerate large dense linear algebra
  by 10--100x, **but**:
  - Introduces platform-specific native binary deployment requirements.
  - Must be verified per target RID (Linux x64, Windows x64, macOS arm64).
  - Verify Native AOT / trimming behavior before enabling `<PublishAot>true</PublishAot>`.
  - Keep a clean pure-managed fallback for unsupported architectures or minimal
    container images.

## 7. Verification Checklist

- [ ] `SearchValues<T>` and `TensorPrimitives` evaluated before writing custom vector loops.
- [ ] Every `Vector128`/`256`/`512` loop checks `IsHardwareAccelerated` and includes a scalar tail.
- [ ] Runtime ISA dispatch returns an explicit portable fallback (zero null-forgiving assumptions).
- [ ] `[SkipLocalsInit]` buffers are fully written before any byte is read.
- [ ] `MathNet.Numerics` loops reuse destination matrices (`Multiply(other, result)`) instead of allocating via operators.
- [ ] Native MKL/OpenBLAS providers are validated per RID with a managed fallback plan.
