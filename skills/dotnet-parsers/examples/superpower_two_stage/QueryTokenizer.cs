using Superpower;
using Superpower.Parsers;
using Superpower.Tokenizers;

namespace Example.SuperpowerQuery;

internal static class QueryTokenizer
{
    public static Tokenizer<QueryToken> Instance { get; } = new TokenizerBuilder<QueryToken>()
        .Ignore(Span.WhiteSpace)
        .Match(Character.EqualTo('='), QueryToken.Equal)
        .Match(Character.EqualTo('>'), QueryToken.GreaterThan)
        .Match(Character.EqualTo('('), QueryToken.LParen)
        .Match(Character.EqualTo(')'), QueryToken.RParen)
        // requireDelimiters prevents matching "android" as keyword "and" + "roid".
        .Match(Span.EqualToIgnoreCase("and"), QueryToken.And, requireDelimiters: true)
        .Match(Numerics.Integer, QueryToken.Integer)
        .Match(Identifier.CStyle, QueryToken.Identifier)
        .Build();
}
