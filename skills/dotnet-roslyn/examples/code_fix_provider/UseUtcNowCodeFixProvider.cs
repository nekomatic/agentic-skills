using System.Collections.Immutable;
using System.Composition;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Example.Roslyn.CodeFixes;

/// <summary>
/// Replaces flagged <c>DateTime.Now</c> accesses with <c>DateTime.UtcNow</c> while
/// preserving leading/trailing trivia and supporting Solution/Project/Document Fix-All.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(UseUtcNowCodeFixProvider)), Shared]
public sealed class UseUtcNowCodeFixProvider : CodeFixProvider
{
    private const string EquivalenceKey = nameof(UseUtcNowCodeFixProvider) + ".UtcNow";

    public override ImmutableArray<string> FixableDiagnosticIds =>
        ImmutableArray.Create("EX0001");

    public override FixAllProvider GetFixAllProvider() =>
        WellKnownFixAllProviders.BatchFixer;

    public override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        var root = await context.Document
            .GetSyntaxRootAsync(context.CancellationToken)
            .ConfigureAwait(false);
        if (root is null || context.Diagnostics.IsEmpty)
        {
            return;
        }

        var diagnostic = context.Diagnostics[0];
        var node = root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true);

        if (node.FirstAncestorOrSelf<MemberAccessExpressionSyntax>() is { } memberAccess)
        {
            context.RegisterCodeFix(
                CodeAction.Create(
                    title: "Replace with DateTime.UtcNow",
                    createChangedDocument: ct => ReplaceMemberAsync(context.Document, memberAccess, ct),
                    equivalenceKey: EquivalenceKey),
                diagnostic);
            return;
        }

        if (node.FirstAncestorOrSelf<IdentifierNameSyntax>() is { Identifier.ValueText: "Now" } identifier)
        {
            context.RegisterCodeFix(
                CodeAction.Create(
                    title: "Replace with UtcNow",
                    createChangedDocument: ct => ReplaceIdentifierAsync(context.Document, identifier, ct),
                    equivalenceKey: EquivalenceKey),
                diagnostic);
        }
    }

    private static async Task<Document> ReplaceMemberAsync(
        Document document,
        MemberAccessExpressionSyntax memberAccess,
        CancellationToken ct)
    {
        var root = await document.GetSyntaxRootAsync(ct).ConfigureAwait(false);
        if (root is null)
        {
            return document;
        }

        var utcNowName = SyntaxFactory.IdentifierName("UtcNow")
            .WithTriviaFrom(memberAccess.Name);
        var updated = memberAccess.WithName(utcNowName);
        return document.WithSyntaxRoot(root.ReplaceNode(memberAccess, updated));
    }

    private static async Task<Document> ReplaceIdentifierAsync(
        Document document,
        IdentifierNameSyntax identifier,
        CancellationToken ct)
    {
        var root = await document.GetSyntaxRootAsync(ct).ConfigureAwait(false);
        if (root is null)
        {
            return document;
        }

        var utcNowIdentifier = SyntaxFactory.IdentifierName("UtcNow")
            .WithTriviaFrom(identifier);
        return document.WithSyntaxRoot(root.ReplaceNode(identifier, utcNowIdentifier));
    }
}
