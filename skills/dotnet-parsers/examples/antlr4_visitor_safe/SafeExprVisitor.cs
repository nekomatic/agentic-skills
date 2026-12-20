using System.Globalization;
using System.Runtime.CompilerServices;

namespace Example.AntlrSafe;

internal abstract record SafeExprAst;
internal sealed record IntLiteralAst(long Value) : SafeExprAst;
internal sealed record BinaryOpAst(string Op, SafeExprAst Left, SafeExprAst Right) : SafeExprAst;

// Depth- and node-budgeted pure AST builder.
// Wire the methods below from your generated ExprBaseVisitor<SafeExprAst> overrides.
internal sealed class SafeExprVisitor(int maxDepth = 64, int maxNodes = 4096)
{
    private int _depth;
    private int _nodes;

    public SafeExprAst VisitInt(string text)
    {
        CountNode();
        return long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out long value)
            ? new IntLiteralAst(value)
            : throw new InvalidDataException("Integer literal out of range.");
    }

    public SafeExprAst VisitBinary(
        string op,
        Func<SafeExprAst> visitLeft,
        Func<SafeExprAst> visitRight)
    {
        RuntimeHelpers.EnsureSufficientExecutionStack();
        if (++_depth > maxDepth)
            throw new InvalidDataException($"AST nesting exceeded {maxDepth}.");
        CountNode();

        try
        {
            return new BinaryOpAst(op, visitLeft(), visitRight());
        }
        finally
        {
            _depth--;
        }
    }

    private void CountNode()
    {
        if (++_nodes > maxNodes)
            throw new InvalidDataException($"AST node count exceeded {maxNodes}.");
    }
}
