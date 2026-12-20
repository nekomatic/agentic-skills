// Build-only file (excluded from Compile and passed as AdditionalFiles by Parlot.SourceGenerator).
using Parlot.Fluent;
using Parlot.SourceGenerator;
using static Parlot.Fluent.Parsers;

namespace Example.ParlotAot;

internal static partial class ExpressionParser
{
    [GenerateParser(nameof(TryParse), MaxRecursionDepth = MaxNestingDepth)]
    private static Parser<ExprAst> Build()
    {
        var expr = Deferred<ExprAst>();

        var number = Terms.Integer()
            .Then<ExprAst>(static value => new NumberAst(value));

        var grouped = Between(Terms.Char('('), expr, Terms.Char(')'));

        var primary = OneOf(number, grouped);

        var operators = primary.Operators(
            Unary(Terms.Char('-'), static operand => (ExprAst)new UnaryNegAst(operand)),
            LeftAssociative(
                (Terms.Char('*'), static (left, right) => (ExprAst)new BinaryAst('*', left, right)),
                (Terms.Char('/'), static (left, right) => (ExprAst)new BinaryAst('/', left, right))),
            LeftAssociative(
                (Terms.Char('+'), static (left, right) => (ExprAst)new BinaryAst('+', left, right)),
                (Terms.Char('-'), static (left, right) => (ExprAst)new BinaryAst('-', left, right))));

        expr.Parser = operators;

        return expr.Eof();
    }
}
