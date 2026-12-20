using Antlr4.Runtime;
using Antlr4.Runtime.Atn;
using Antlr4.Runtime.Misc;
using Antlr4.Runtime.Tree;

namespace Example.AntlrSafe;

// Two-stage SLL (BailErrorStrategy) -> LL fallback with stripped console listeners.
internal static class SafeAntlrRunner
{
    public const int MaxInputChars = 16 * 1024;
    public const int MaxErrors = 16;

    public static TTree ParseWithFallback<TLexer, TParser, TTree>(
        string input,
        Func<ICharStream, TLexer> createLexer,
        Func<ITokenStream, TParser> createParser,
        Func<TParser, TTree> entryRule,
        out IReadOnlyList<DiagnosticEntry> diagnostics)
        where TLexer : Lexer
        where TParser : Parser
        where TTree : IParseTree
    {
        ArgumentNullException.ThrowIfNull(input);
        if (input.Length > MaxInputChars)
            throw new InvalidDataException($"Input exceeded {MaxInputChars} characters.");

        var chars = CharStreams.fromString(input);
        var lexer = createLexer(chars);
        lexer.RemoveErrorListeners();

        var collector = new BoundedErrorListener(MaxErrors);
        lexer.AddErrorListener(collector);

        var tokens = new CommonTokenStream(lexer);
        var parser = createParser(tokens);
        parser.RemoveErrorListeners();
        parser.Interpreter.PredictionMode = PredictionMode.SLL;
        parser.ErrorHandler = new BailErrorStrategy();

        try
        {
            var tree = entryRule(parser);
            diagnostics = collector.Diagnostics;
            return tree;
        }
        catch (ParseCancellationException)
        {
            tokens.Reset();
            parser.Reset();
            parser.AddErrorListener(collector);
            parser.ErrorHandler = new DefaultErrorStrategy();
            parser.Interpreter.PredictionMode = PredictionMode.LL;
            var tree = entryRule(parser);
            diagnostics = collector.Diagnostics;
            return tree;
        }
    }
}
