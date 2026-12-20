using System.Collections.Immutable;
using Superpower;
using Superpower.Model;
using Superpower.Parsers;

namespace Example.SuperpowerQuery;

internal sealed record QueryParseOutcome(
    bool Succeeded,
    ImmutableArray<FilterCondition> Conditions,
    string ErrorCode,
    int Line,
    int Column);

internal static class QueryParser
{
    public const int MaxInputChars = 4 * 1024;
    public const int MaxTokenCount = 256;

    private static readonly TokenListParser<QueryToken, QueryToken> ComparisonOp =
        Token.EqualTo(QueryToken.Equal).Value(QueryToken.Equal)
            .Or(Token.EqualTo(QueryToken.GreaterThan).Value(QueryToken.GreaterThan));

    private static readonly TokenListParser<QueryToken, FilterCondition> Condition =
        from field in Token.EqualTo(QueryToken.Identifier)
        from op in ComparisonOp
        from number in Token.EqualTo(QueryToken.Integer).Apply(Numerics.IntegerInt64)
        select new FilterCondition(
            field.ToStringValue(),
            op,
            number,
            field.Position.Line,
            field.Position.Column);

    private static readonly TokenListParser<QueryToken, FilterCondition[]> Root =
        Condition.ManyDelimitedBy(Token.EqualTo(QueryToken.And)).AtEnd();

    public static QueryParseOutcome TryParse(string input)
    {
        if (input.Length == 0 || input.Length > MaxInputChars)
            return new QueryParseOutcome(false, [], "INPUT_SIZE_OUT_OF_RANGE", 1, 1);

        var tokenResult = QueryTokenizer.Instance.TryTokenize(input);
        if (!tokenResult.HasValue)
        {
            return new QueryParseOutcome(
                false,
                [],
                "LEX_ERROR",
                tokenResult.ErrorPosition.Line,
                tokenResult.ErrorPosition.Column);
        }

        if (tokenResult.Value.Count() > MaxTokenCount)
            return new QueryParseOutcome(false, [], "TOKEN_LIMIT_EXCEEDED", 1, 1);

        var parseResult = Root.TryParse(tokenResult.Value);
        if (!parseResult.HasValue)
        {
            return new QueryParseOutcome(
                false,
                [],
                "SYNTAX_ERROR",
                parseResult.ErrorPosition.Line,
                parseResult.ErrorPosition.Column);
        }

        return new QueryParseOutcome(true, [.. parseResult.Value], string.Empty, 0, 0);
    }
}
