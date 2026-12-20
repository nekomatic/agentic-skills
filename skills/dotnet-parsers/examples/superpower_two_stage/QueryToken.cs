namespace Example.SuperpowerQuery;

internal enum QueryToken
{
    None,
    Identifier,
    Integer,
    Equal,
    GreaterThan,
    And,
    LParen,
    RParen
}

internal sealed record FilterCondition(string Field, QueryToken Operator, long Value, int Line, int Column);
