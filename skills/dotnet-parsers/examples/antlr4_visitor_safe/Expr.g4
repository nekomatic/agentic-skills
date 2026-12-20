grammar Expr;

// Pure labeled grammar (zero embedded C# actions, portable across ANTLR4 targets).
// Generate with: antlr4 -Dlanguage=CSharp -visitor -no-listener Expr.g4

root
    : expr EOF
    ;

expr
    : expr op=('*' | '/') expr    # MulDivExpr
    | expr op=('+' | '-') expr    # AddSubExpr
    | '(' expr ')'                # ParenExpr
    | INT                         # IntExpr
    ;

INT : [0-9]+ ;
WS  : [ \t\r\n]+ -> skip ;
