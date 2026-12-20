using Antlr4.Runtime;

namespace Example.AntlrSafe;

internal sealed record DiagnosticEntry(int Line, int Column, string Code);

internal sealed class BoundedErrorListener(int maxErrors)
    : IAntlrErrorListener<int>, IAntlrErrorListener<IToken>
{
    private readonly int _cap = Math.Max(1, maxErrors);
    private readonly List<DiagnosticEntry> _entries = [];

    public IReadOnlyList<DiagnosticEntry> Entries => _entries;

    public void SyntaxError(
        TextWriter output,
        IRecognizer recognizer,
        int offendingSymbol,
        int line,
        int charPositionInLine,
        string msg,
        RecognitionException e)
        => Record(line, charPositionInLine, "LEX_ERROR");

    public void SyntaxError(
        TextWriter output,
        IRecognizer recognizer,
        IToken offendingSymbol,
        int line,
        int charPositionInLine,
        string msg,
        RecognitionException e)
        => Record(line, charPositionInLine, "PARSE_ERROR");

    private void Record(int line, int column, string code)
    {
        if (_entries.Count >= _cap)
            throw new OperationCanceledException("Syntax error budget exceeded.");
        // Omit raw user tokens/messages to prevent data leaks at API boundaries.
        _entries.Add(new DiagnosticEntry(line, column, code));
    }
}
