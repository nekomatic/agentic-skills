using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Example.Roslyn.Analyzers;

/// <summary>
/// Flags direct reads of <c>System.DateTime.Now</c> using semantic IOperation inspection
/// and compilation-start symbol caching (immune to aliases, using static, and global::).
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class BanDateTimeNowAnalyzer : DiagnosticAnalyzer
{
    public const string DiagnosticId = "EX0001";

    private static readonly DiagnosticDescriptor Rule = new(
        id: DiagnosticId,
        title: "Avoid DateTime.Now",
        messageFormat: "Use injected TimeProvider.GetUtcNow() or DateTime.UtcNow instead of '{0}'",
        category: "Reliability",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "Direct local wall-clock reads prevent deterministic testing and vary across time zones.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(Rule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();

        context.RegisterCompilationStartAction(static start =>
        {
            var dateTimeType = start.Compilation.GetTypeByMetadataName("System.DateTime");
            if (dateTimeType is null)
            {
                return;
            }

            start.RegisterOperationAction(opContext =>
            {
                opContext.CancellationToken.ThrowIfCancellationRequested();

                if (opContext.Operation is not IPropertyReferenceOperation propertyRef ||
                    propertyRef.IsImplicit)
                {
                    return;
                }

                if (SymbolEqualityComparer.Default.Equals(propertyRef.Property.ContainingType, dateTimeType) &&
                    string.Equals(propertyRef.Property.Name, "Now", System.StringComparison.Ordinal))
                {
                    var location = propertyRef.Syntax.GetLocation();
                    opContext.ReportDiagnostic(Diagnostic.Create(Rule, location, "DateTime.Now"));
                }
            }, OperationKind.PropertyReference);
        });
    }
}
