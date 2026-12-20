using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Engines;

// Note: BenchmarkDotNet generates a subclass per benchmark, so the class cannot be sealed.
[MemoryDiagnoser]
[GcServer(true)] // Pin GC mode explicitly so .NET 9/10 DATAS defaults stay comparable.
public class TelemetryFormattingBenchmarks
{
    private readonly Consumer _consumer = new();
    private string _rawTags = string.Empty;

    [Params(16, 128)]
    public int TagCount { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        _rawTags = string.Join(',', Enumerable.Range(0, TagCount).Select(i => $"k{i}=v{i}"));
    }

    [Benchmark(Baseline = true)]
    public int CountTagsWithSplit()
    {
        return _rawTags.Split(',').Length;
    }

    [Benchmark]
    public int CountTagsWithSpan()
    {
        ReadOnlySpan<char> remaining = _rawTags.AsSpan();
        int count = 0;

        while (!remaining.IsEmpty)
        {
            int separator = remaining.IndexOf(',');
            ReadOnlySpan<char> segment = separator < 0 ? remaining : remaining[..separator];
            _consumer.Consume(segment.Length);
            count++;
            remaining = separator < 0 ? [] : remaining[(separator + 1)..];
        }

        return count;
    }
}
