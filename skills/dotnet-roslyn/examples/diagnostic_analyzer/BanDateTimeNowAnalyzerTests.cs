using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis.CSharp.Testing;
using Microsoft.CodeAnalysis.Testing;
using Xunit;

namespace Example.Roslyn.Analyzers.Tests;

public sealed class BanDateTimeNowAnalyzerTests
{
    private static CSharpAnalyzerTest<BanDateTimeNowAnalyzer, DefaultVerifier> CreateTest(string source) =>
        new()
        {
            TestCode = source,
            ReferenceAssemblies = ReferenceAssemblies.Net.Net80,
        };

    [Fact]
    public async Task ReportsDiagnostic_OnDirectAndAliasedAccessAsync()
    {
        const string code = """
            using System;
            using Clock = System.DateTime;

            internal sealed class Sample
            {
                public DateTime ReadDirect() => {|#0:DateTime.Now|};
                public DateTime ReadAliased() => {|#1:Clock.Now|};
                public DateTime ReadGlobal() => {|#2:global::System.DateTime.Now|};
            }
            """;

        var test = CreateTest(code);
        test.ExpectedDiagnostics.AddRange(
        [
            new DiagnosticResult(BanDateTimeNowAnalyzer.DiagnosticId, Microsoft.CodeAnalysis.DiagnosticSeverity.Warning)
                .WithLocation(0)
                .WithArguments("DateTime.Now"),
            new DiagnosticResult(BanDateTimeNowAnalyzer.DiagnosticId, Microsoft.CodeAnalysis.DiagnosticSeverity.Warning)
                .WithLocation(1)
                .WithArguments("DateTime.Now"),
            new DiagnosticResult(BanDateTimeNowAnalyzer.DiagnosticId, Microsoft.CodeAnalysis.DiagnosticSeverity.Warning)
                .WithLocation(2)
                .WithArguments("DateTime.Now"),
        ]);

        await test.RunAsync(CancellationToken.None);
    }

    [Fact]
    public async Task IgnoresUtcNowAndCustomDateTimeTypeAsync()
    {
        const string code = """
            using System;

            namespace Custom
            {
                internal static class DateTime
                {
                    public static int Now => 42;
                }
            }

            internal sealed class Sample
            {
                public System.DateTime ReadUtc() => System.DateTime.UtcNow;
                public int ReadCustom() => Custom.DateTime.Now;
            }
            """;

        var test = CreateTest(code);
        await test.RunAsync(CancellationToken.None);
    }
}
