using Sprache;

namespace Example.SpracheDsl;

// Demonstrates Sprache hygiene:
// - Parse.Ref for cyclic rules (avoids static init null capture)
// - Token() isolated to delimiters / outer boundaries, never inside lexical rules
// - CommentParser + Commented() for preserved trivia
// - Keyword guard with Parse.Not(...)
// - XOr() cut semantics over Or()
// - SelectMany dynamic context matching (closing tag must match opening tag)
internal static class TemplateGrammar
{
    private static readonly CommentParser Comments = new("//", "/*", "*/", Environment.NewLine);

    private static readonly Parser<string> Identifier =
        from first in Parse.Letter.Or(Parse.Char('_'))
        from rest in Parse.LetterOrDigit.Or(Parse.Char('_')).Many().Text()
        select first + rest;

    private static readonly Parser<string> SectionKeyword =
        from kw in Parse.String("section").Text()
        from _ in Parse.Not(Parse.LetterOrDigit.Or(Parse.Char('_')))
        from ws in Parse.WhiteSpace.AtLeastOnce()
        select kw;

    private static readonly Parser<TemplateNode> LiteralText =
        Parse.AnyChar.Except(Parse.String("${").Or(Parse.String("{{#")).Or(Parse.String("{{/")))
            .AtLeastOnce()
            .Text()
            .Select(static text => (TemplateNode)new TextNode(text))
            .Positioned();

    private static readonly Parser<TemplateNode> VariableTag =
        (from open in Parse.String("${")
         from name in Identifier.Token()
         from close in Parse.Char('}')
         select (TemplateNode)new VariableNode(name))
        .Positioned()
        .Named("variable");

    private static readonly Parser<TemplateNode> SectionBlock =
        (from openStart in Parse.String("{{#")
         from _ in SectionKeyword
         from tagName in Identifier.Token()
         from openEnd in Parse.String("}}")
         from body in Parse.Ref(() => Node).Many()
         from closeStart in Parse.String("{{/")
         from closeName in Identifier.Token()
         where string.Equals(closeName, tagName, StringComparison.Ordinal)
         from closeEnd in Parse.String("}}")
         select (TemplateNode)new SectionNode(tagName, body.ToArray(), []))
        .Positioned()
        .Named("section");

    private static readonly Parser<TemplateNode> CommentedSection =
        SectionBlock.Commented(Comments).Select(static commented =>
            commented.Value is SectionNode sec
                ? (TemplateNode)(sec with { LeadingComments = commented.LeadingComments.ToArray() })
                : commented.Value);

    private static readonly Parser<TemplateNode> Node =
        VariableTag
            .XOr(CommentedSection)
            .XOr(LiteralText);

    // Root anchored with .End() so trailing invalid syntax cannot succeed silently.
    public static readonly Parser<IReadOnlyList<TemplateNode>> Document =
        Node.Many().Select(static nodes => (IReadOnlyList<TemplateNode>)nodes.ToArray()).End();
}
