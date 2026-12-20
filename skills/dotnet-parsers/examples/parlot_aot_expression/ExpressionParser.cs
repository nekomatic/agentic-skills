namespace Example.ParlotAot;

// Compiled into the consuming assembly with zero runtime reference to Parlot.
// Requires Roslyn 5.0+ (.NET SDK 10.0.100+) and LangVersion 10+ to run Parlot.SourceGenerator.
internal static partial class ExpressionParser
{
    public const int MaxInputChars = 8 * 1024;
    public const int MaxNestingDepth = 32;

    // Implemented by Parlot.SourceGenerator from ExpressionParser.parlot.cs.
    public static partial bool TryParse(
        string input,
        CancellationToken cancellationToken,
        out ExprAst? expression);

    public static bool TryParseBounded(
        string input,
        CancellationToken cancellationToken,
        out ExprAst? expression,
        out string errorCode)
    {
        expression = null;
        if (input.Length == 0 || input.Length > MaxInputChars)
        {
            errorCode = "INPUT_SIZE_OUT_OF_RANGE";
            return false;
        }

        try
        {
            if (TryParse(input, cancellationToken, out expression) && expression is not null)
            {
                errorCode = string.Empty;
                return true;
            }

            errorCode = "SYNTAX_INVALID";
            return false;
        }
        catch (OperationCanceledException)
        {
            expression = null;
            errorCode = "PARSE_TIMEOUT";
            return false;
        }
    }
}
