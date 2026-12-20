using Sprache;

namespace Example.SpracheDsl;

internal static class TemplateRunner
{
    public const int MaxTemplateChars = 16 * 1024;
    public const int MaxSectionDepth = 16;

    public static bool TryParse(
        string input,
        out IReadOnlyList<TemplateNode> nodes,
        out string errorCode)
    {
        nodes = [];
        if (input.Length > MaxTemplateChars)
        {
            errorCode = "TEMPLATE_TOO_LARGE";
            return false;
        }

        // Sprache has no built-in MaxRecursionDepth; pre-scan open/close section nesting.
        if (!CheckSectionDepth(input, MaxSectionDepth))
        {
            errorCode = "NESTING_DEPTH_EXCEEDED";
            return false;
        }

        var result = TemplateGrammar.Document.TryParse(input);
        if (result.WasSuccessful)
        {
            nodes = result.Value;
            errorCode = string.Empty;
            return true;
        }

        errorCode = $"SYNTAX_ERROR_L{result.Remainder.Line}_C{result.Remainder.Column}";
        return false;
    }

    private static bool CheckSectionDepth(ReadOnlySpan<char> span, int maxDepth)
    {
        int depth = 0;
        for (int i = 0; i <= span.Length - 3; i++)
        {
            if (span[i] == '{' && span[i + 1] == '{')
            {
                if (span[i + 2] == '#' && ++depth > maxDepth)
                    return false;
                if (span[i + 2] == '/' && depth > 0)
                    depth--;
            }
        }

        return true;
    }
}
