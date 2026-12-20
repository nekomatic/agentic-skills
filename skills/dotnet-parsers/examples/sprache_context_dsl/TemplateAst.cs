using Sprache;

namespace Example.SpracheDsl;

internal abstract record TemplateNode : IPositionAware<TemplateNode>
{
    public int Line { get; private set; }
    public int Column { get; private set; }

    public TemplateNode SetPos(Position startPos, int length)
    {
        Line = startPos.Line;
        Column = startPos.Column;
        return this;
    }
}

internal sealed record TextNode(string Content) : TemplateNode;

internal sealed record VariableNode(string Name) : TemplateNode;

internal sealed record SectionNode(
    string TagName,
    IReadOnlyList<TemplateNode> Body,
    IReadOnlyList<string> LeadingComments) : TemplateNode;
