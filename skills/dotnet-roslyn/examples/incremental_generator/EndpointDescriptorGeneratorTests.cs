using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace Example.Roslyn.Generators.Tests;

public sealed class EndpointDescriptorGeneratorTests
{
    private static readonly CSharpParseOptions ParseOptions =
        CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.CSharp12);

    private static CSharpCompilation CreateCompilation(string source)
    {
        var tree = CSharpSyntaxTree.ParseText(source, ParseOptions);
        var references = new[]
        {
            MetadataReference.CreateFromFile(typeof(object).Assembly.Location),
        };

        return CSharpCompilation.Create(
            assemblyName: "Example.Consumer",
            syntaxTrees: new[] { tree },
            references: references,
            options: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
    }

    private static GeneratorDriver CreateTrackedDriver() =>
        CSharpGeneratorDriver.Create(
            generators: new[] { new EndpointDescriptorGenerator().AsSourceGenerator() },
            parseOptions: ParseOptions,
            driverOptions: new GeneratorDriverOptions(
                disabledOutputs: IncrementalGeneratorOutputKind.None,
                trackIncrementalGeneratorSteps: true));

    [Fact]
    public void AddingUnrelatedType_KeepsOutputCached()
    {
        const string initial = """
            using Example.Routing;

            namespace Sample.Api;

            [GenerateEndpointDescriptor("/orders", "v1", "orders")]
            internal sealed partial class GetOrdersEndpoint
            {
            }
            """;

        var compilation1 = CreateCompilation(initial);
        var driver = CreateTrackedDriver();
        driver = driver.RunGeneratorsAndUpdateCompilation(
            compilation1,
            out var updated1,
            out var genDiagnostics1);

        Assert.Empty(genDiagnostics1);
        Assert.Empty(updated1.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error));

        var unrelatedTree = CSharpSyntaxTree.ParseText(
            "namespace Sample.Api; internal sealed class UnrelatedHelper { }",
            ParseOptions);
        var compilation2 = compilation1.AddSyntaxTrees(unrelatedTree);

        driver = driver.RunGenerators(compilation2);
        var result = driver.GetRunResult().Results.Single();

        Assert.True(result.TrackedSteps.TryGetValue(
            EndpointGeneratorStepNames.ExtractEndpoints,
            out var steps));

        var reasons = steps
            .SelectMany(step => step.Outputs)
            .Select(output => output.Reason)
            .ToArray();

        Assert.NotEmpty(reasons);
        Assert.All(reasons, reason =>
            Assert.True(reason is IncrementalStepRunReason.Cached or IncrementalStepRunReason.Unchanged));
    }
}
