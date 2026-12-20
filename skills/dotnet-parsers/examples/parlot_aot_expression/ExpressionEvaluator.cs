using System.Runtime.CompilerServices;

namespace Example.ParlotAot;

// Separate evaluation pass: checked arithmetic + explicit depth & stack guards (zero Expression.Compile).
internal static class ExpressionEvaluator
{
    public static long Evaluate(ExprAst node, int maxDepth = ExpressionParser.MaxNestingDepth)
        => EvalCore(node, depth: 0, maxDepth);

    private static long EvalCore(ExprAst node, int depth, int maxDepth)
    {
        RuntimeHelpers.EnsureSufficientExecutionStack();
        if (depth > maxDepth)
            throw new InvalidDataException($"Expression depth exceeded {maxDepth}.");

        return node switch
        {
            NumberAst num => num.Value,
            UnaryNegAst neg => checked(-EvalCore(neg.Operand, depth + 1, maxDepth)),
            BinaryAst bin => Apply(
                bin.Operator,
                EvalCore(bin.Left, depth + 1, maxDepth),
                EvalCore(bin.Right, depth + 1, maxDepth)),
            _ => throw new InvalidDataException("Unsupported AST node.")
        };
    }

    private static long Apply(char op, long left, long right) => op switch
    {
        '+' => checked(left + right),
        '-' => checked(left - right),
        '*' => checked(left * right),
        '/' => right == 0
            ? throw new DivideByZeroException("Division by zero in expression.")
            : checked(left / right),
        _ => throw new InvalidDataException($"Unsupported operator '{op}'.")
    };
}
