namespace Example.ParlotAot;

internal abstract record ExprAst;

internal sealed record NumberAst(long Value) : ExprAst;

internal sealed record UnaryNegAst(ExprAst Operand) : ExprAst;

internal sealed record BinaryAst(char Operator, ExprAst Left, ExprAst Right) : ExprAst;
