using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Example.Roslyn.Rewriters;

/// <summary>
/// Semantic, trivia-preserving <see cref="CSharpSyntaxRewriter"/> that renames
/// references to a specific <see cref="ISymbol"/> without corrupting shadowed
/// locals, strings, comments, or preprocessor directives.
/// </summary>
internal sealed class SafeIdentifierRenameRewriter : CSharpSyntaxRewriter
{
    private readonly SemanticModel _semanticModel;
    private readonly ISymbol _targetSymbol;
    private readonly string _newName;
    private readonly CancellationToken _cancellationToken;

    public SafeIdentifierRenameRewriter(
        SemanticModel semanticModel,
        ISymbol targetSymbol,
        string newName,
        CancellationToken cancellationToken)
    {
        _semanticModel = semanticModel;
        _targetSymbol = targetSymbol;
        _newName = newName;
        _cancellationToken = cancellationToken;
    }

    public override SyntaxNode? VisitIdentifierName(IdentifierNameSyntax node)
    {
        _cancellationToken.ThrowIfCancellationRequested();

        var resolved = _semanticModel.GetSymbolInfo(node, _cancellationToken).Symbol;
        if (SymbolEqualityComparer.Default.Equals(resolved, _targetSymbol))
        {
            return SyntaxFactory.IdentifierName(_newName).WithTriviaFrom(node);
        }

        return base.VisitIdentifierName(node);
    }

    /// <summary>
    /// Chooses <paramref name="shortName"/> only when speculative binding resolves
    /// to <paramref name="expectedSymbol"/>; falls back to <paramref name="globalQualifiedName"/>
    /// whenever a local declaration shadows the short name.
    /// </summary>
    public static string ResolveShadowSafeTypeName(
        SemanticModel semanticModel,
        int position,
        INamedTypeSymbol expectedSymbol,
        string shortName,
        string globalQualifiedName,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var candidate = SyntaxFactory.ParseTypeName(shortName);
        var speculative = semanticModel.GetSpeculativeSymbolInfo(
            position,
            candidate,
            SpeculativeBindingOption.BindAsTypeOrNamespace);

        return SymbolEqualityComparer.Default.Equals(speculative.Symbol, expectedSymbol)
            ? shortName
            : globalQualifiedName;
    }
}
