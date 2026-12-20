using System.Collections.Frozen;

namespace SecurityExamples.MtlsX509;

internal sealed record MtlsOptions
{
    public const string SectionName = "CertAuth";

    public required FrozenSet<string> AllowedIssuers { get; init; }
    public required FrozenSet<string> AllowedThumbprints { get; init; }
    public required string ProxyHeaderName { get; init; }
}
