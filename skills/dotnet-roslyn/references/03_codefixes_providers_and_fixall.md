# 03. CodeFixProvider, FixAllProvider & Trivia Preservation

A great diagnostic tells developers what is wrong; a safe `CodeFixProvider` fixes
it cleanly across a single call site, file, project, or entire solution without
stripping comments, breaking formatting, or altering exception semantics.

## Core Contract

Place `CodeFixProvider` classes in a **separate `.CodeFixes` project** from
pure `DiagnosticAnalyzer` rules so build-only consumers never pull in
`Microsoft.CodeAnalysis.CSharp.Workspaces`.

```csharp
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(UseUtcNowCodeFixProvider)), Shared]
public sealed class UseUtcNowCodeFixProvider : CodeFixProvider
{
    public override ImmutableArray<string> FixableDiagnosticIds => ["MY0001"];

    public override FixAllProvider GetFixAllProvider() =>
        WellKnownFixAllProviders.BatchFixer;

    public override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        var root = await context.Document
            .GetSyntaxRootAsync(context.CancellationToken)
            .ConfigureAwait(false);
        if (root is null)
        {
            return;
        }

        var diagnostic = context.Diagnostics[0];
        var memberAccess = root.FindNode(diagnostic.Location.SourceSpan)
            .FirstAncestorOrSelf<MemberAccessExpressionSyntax>();
        if (memberAccess is null)
        {
            return;
        }

        context.RegisterCodeFix(
            CodeAction.Create(
                title: "Replace with DateTime.UtcNow",
                createChangedDocument: ct => ReplaceAsync(context.Document, memberAccess, ct),
                equivalenceKey: nameof(UseUtcNowCodeFixProvider)),
            diagnostic);
    }

    private static async Task<Document> ReplaceAsync(
        Document document,
        MemberAccessExpressionSyntax memberAccess,
        CancellationToken ct)
    {
        var root = await document.GetSyntaxRootAsync(ct).ConfigureAwait(false);
        if (root is null)
        {
            return document;
        }

        var replacementName = SyntaxFactory.IdentifierName("UtcNow")
            .WithTriviaFrom(memberAccess.Name);
        return document.WithSyntaxRoot(root.ReplaceNode(memberAccess, memberAccess.WithName(replacementName)));
    }
}
```

## Mandatory Fix-All Details

1. **`GetFixAllProvider()`**: Return `WellKnownFixAllProviders.BatchFixer` unless
   fixes interact across documents in a way that requires a custom
   `FixAllProvider`.
2. **`equivalenceKey`**: Always pass a stable, unique `equivalenceKey` string to
   `CodeAction.Create(...)`. Without it, `BatchFixer` refuses to aggregate fixes
   across documents, projects, or solutions.
3. **Immutable edits**: Always return a new `Document` via `WithSyntaxRoot` or
   `DocumentEditor.GetChangedDocument()`. Never attempt to mutate nodes in
   place.

## Preserving Trivia & Operator Precedence

- Call `.WithTriviaFrom(original)` (or copy leading and trailing trivia
  explicitly) on every replaced token or node so inline comments, license
  headers, indentation, and `#pragma` directives survive.
- When substituting an expression inside a larger expression (for example
  replacing an operand inside `* c`), wrap it in
  `SyntaxFactory.ParenthesizedExpression(replacement)` and attach
  `Simplifier.Annotation` so Roslyn removes redundant parentheses safely while
  never flipping precedence.
- Avoid blanket `NormalizeWhitespace()` over entire files; it destroys team
  formatting and creates massive PR diffs. Apply `Formatter.Annotation` only on
  newly synthesized subtrees.

## Multi-Node Edits with `DocumentEditor`

Manual sequential calls to `root.ReplaceNode(...)` fail when modifying two or
more nodes in one document because the first replacement creates a new tree and
invalidates references to the remaining original nodes. Use `DocumentEditor`
(`Microsoft.CodeAnalysis.Editing`) to queue all edits against the original tree:

```csharp
var editor = await DocumentEditor.CreateAsync(document, ct).ConfigureAwait(false);
foreach (var target in targets)
{
    var replacement = SyntaxFactory.IdentifierName("NewName").WithTriviaFrom(target);
    editor.ReplaceNode(target, replacement);
}

return editor.GetChangedDocument();
```

## Speculative Name Checking & `CA1511` Exception Delta

- **Shadow-safe short names**: Before emitting a shortened type name (like
  `ArgumentNullException` instead of `global::System.ArgumentNullException`),
  call `SemanticModel.GetSpeculativeSymbolInfo(position, candidateType, SpeculativeBindingOption.BindAsTypeOrNamespace)`.
  Emit the short name only when `SymbolEqualityComparer.Default.Equals(info.Symbol, targetSymbol)`
  is `true`; otherwise fall back to `global::`.
- **`CA1511` behavior delta**: Automated refactors replacing
  `if (string.IsNullOrEmpty(s)) throw new ArgumentException(...)` with
  `ArgumentException.ThrowIfNullOrEmpty(s)` change the exception thrown for
  `null` from `ArgumentException` to `ArgumentNullException`. Always verify
  public contracts and unit tests before running batch `CA1511` fixes.

## Testing Code Fixes

Use `Microsoft.CodeAnalysis.CSharp.Testing` (`CSharpCodeFixVerifier<TAnalyzer, TCodeFix, DefaultVerifier>`)
in your test project. Cover:

- Positive single-site fix (verifying comments and trivia survive).
- Negative non-match cases (aliased unrelated types, generated files).
- Fix-All across multiple occurrences in one document or multiple documents.
- Speculative shadowing case (a local class named `DateTime` or `ArgumentException`).
