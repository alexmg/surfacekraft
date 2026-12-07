using System.Globalization;
using System.Text;
using Surfacekraft.A2ui.AgentSdk.Core;

namespace Surfacekraft.A2ui.AgentSdk.InferenceFormats.Express;

/// <summary>
/// Lexer and recursive-descent parser for the A2UI Express DSL grammar (<c>Express.g4</c>).
/// Produces the exact same AST (<see cref="StatementNode"/>, <see cref="CallNode"/>, <see cref="CheckNode"/>,
/// <see cref="PathNode"/>, <see cref="VariableNode"/>, <see cref="SkippedNode"/>, <c>List&lt;object?&gt;</c>,
/// <c>Dictionary&lt;string, object?&gt;</c>, and primitives) and line:column error diagnostics as ANTLR4.
/// </summary>
public static class ExpressGrammarParser
{
    private enum TokenType
    {
        Eof,
        LParen,          // (
        RParen,          // )
        LBracket,        // [
        RBracket,        // ]
        LBrace,          // {
        RBrace,          // }
        Comma,           // ,
        Colon,           // :
        Equals,          // =
        At,              // @
        Question,        // ?
        Boolean,         // true | false
        Null,            // null
        Placeholder,     // _
        Path,            // $[a-zA-Z0-9_/]*
        Identifier,      // UAX #31 identifier
        Number,          // [+-]?([0-9]+(\.[0-9]*)?|\.[0-9]+)([eE][+-]?[0-9]+)?
        RawTripleString, // [rR]"""..."""
        RawString,       // [rR]"[^\r\n"]*"
        TripleString,    // """..."""
        StandardString,  // "..."
    }

    private readonly record struct Token(TokenType Type, string Text, int Line, int Column);

    /// <summary>
    /// Lexes and parses an A2UI Express DSL program into a list of top-level <see cref="StatementNode"/>s.
    /// </summary>
    /// <param name="text">The normalized Express DSL source text.</param>
    /// <returns>The parsed statement AST nodes.</returns>
    public static List<StatementNode> ParseProgram(string text)
    {
        var tokens = Tokenize(text);
        var parser = new ParserState(tokens);
        return parser.ParseProgram();
    }

    private static List<Token> Tokenize(string text)
    {
        var tokens = new List<Token>();
        int i = 0;
        int line = 1;
        int col = 0;
        int n = text.Length;

        while (i < n)
        {
            char ch = text[i];

            // Whitespace and semicolons (HIDDEN)
            if (ch is ' ' or '\t' or '\r' or '\n' or ';')
            {
                if (ch == '\n')
                {
                    line++;
                    col = 0;
                }
                else
                {
                    col++;
                }
                i++;
                continue;
            }

            // Line comment: // or #
            if (ch == '#' || (ch == '/' && i + 1 < n && text[i + 1] == '/'))
            {
                while (i < n && text[i] is not ('\r' or '\n'))
                {
                    i++;
                    col++;
                }
                continue;
            }

            // Block comment: /* ... */
            if (ch == '/' && i + 1 < n && text[i + 1] == '*')
            {
                int commentLine = line;
                int commentCol = col;
                i += 2;
                col += 2;
                bool closed = false;
                while (i < n)
                {
                    if (text[i] == '*' && i + 1 < n && text[i + 1] == '/')
                    {
                        i += 2;
                        col += 2;
                        closed = true;
                        break;
                    }
                    if (text[i] == '\n')
                    {
                        line++;
                        col = 0;
                    }
                    else
                    {
                        col++;
                    }
                    i++;
                }
                if (!closed)
                {
                    throw new ExpressParseError("token recognition error at: '/*'", commentLine, commentCol);
                }
                continue;
            }

            int tokLine = line;
            int tokCol = col;

            switch (ch)
            {
                case '(':
                    tokens.Add(new Token(TokenType.LParen, "(", tokLine, tokCol));
                    i++; col++; continue;
                case ')':
                    tokens.Add(new Token(TokenType.RParen, ")", tokLine, tokCol));
                    i++; col++; continue;
                case '[':
                    tokens.Add(new Token(TokenType.LBracket, "[", tokLine, tokCol));
                    i++; col++; continue;
                case ']':
                    tokens.Add(new Token(TokenType.RBracket, "]", tokLine, tokCol));
                    i++; col++; continue;
                case '{':
                    tokens.Add(new Token(TokenType.LBrace, "{", tokLine, tokCol));
                    i++; col++; continue;
                case '}':
                    tokens.Add(new Token(TokenType.RBrace, "}", tokLine, tokCol));
                    i++; col++; continue;
                case ',':
                    tokens.Add(new Token(TokenType.Comma, ",", tokLine, tokCol));
                    i++; col++; continue;
                case ':':
                    tokens.Add(new Token(TokenType.Colon, ":", tokLine, tokCol));
                    i++; col++; continue;
                case '=':
                    tokens.Add(new Token(TokenType.Equals, "=", tokLine, tokCol));
                    i++; col++; continue;
                case '@':
                    tokens.Add(new Token(TokenType.At, "@", tokLine, tokCol));
                    i++; col++; continue;
                case '?':
                    tokens.Add(new Token(TokenType.Question, "?", tokLine, tokCol));
                    i++; col++; continue;
            }

            // Raw string literals: r"""...""" or r"..."
            if (ch is 'r' or 'R' && i + 1 < n && text[i + 1] == '"')
            {
                int start = i;
                if (i + 3 < n && text[i + 2] == '"' && text[i + 3] == '"')
                {
                    i += 4;
                    col += 4;
                    bool closed = false;
                    while (i + 2 < n)
                    {
                        if (text[i] == '"' && text[i + 1] == '"' && text[i + 2] == '"')
                        {
                            i += 3;
                            col += 3;
                            closed = true;
                            break;
                        }
                        if (text[i] == '\n')
                        {
                            line++;
                            col = 0;
                        }
                        else
                        {
                            col++;
                        }
                        i++;
                    }
                    if (!closed)
                    {
                        throw new ExpressParseError($"token recognition error at: '{text[start..]}'", tokLine, tokCol);
                    }
                    tokens.Add(new Token(TokenType.RawTripleString, text[start..i], tokLine, tokCol));
                    continue;
                }
                else
                {
                    i += 2;
                    col += 2;
                    bool closed = false;
                    while (i < n)
                    {
                        char c = text[i];
                        if (c is '\r' or '\n')
                        {
                            break;
                        }
                        if (c == '"')
                        {
                            i++;
                            col++;
                            closed = true;
                            break;
                        }
                        i++;
                        col++;
                    }
                    if (!closed)
                    {
                        throw new ExpressParseError($"token recognition error at: '{text[start..]}'", tokLine, tokCol);
                    }
                    tokens.Add(new Token(TokenType.RawString, text[start..i], tokLine, tokCol));
                    continue;
                }
            }

            // Standard / triple string literals: """...""" or "..."
            if (ch == '"')
            {
                int start = i;
                if (i + 2 < n && text[i + 1] == '"' && text[i + 2] == '"')
                {
                    i += 3;
                    col += 3;
                    bool closed = false;
                    while (i < n)
                    {
                        if (text[i] == '\\')
                        {
                            if (i + 1 >= n)
                                break;
                            if (text[i + 1] == '\n')
                            {
                                line++;
                                col = 0;
                            }
                            else
                            {
                                col += 2;
                            }
                            i += 2;
                            continue;
                        }
                        if (i + 2 < n && text[i] == '"' && text[i + 1] == '"' && text[i + 2] == '"')
                        {
                            i += 3;
                            col += 3;
                            closed = true;
                            break;
                        }
                        if (text[i] == '\n')
                        {
                            line++;
                            col = 0;
                        }
                        else
                        {
                            col++;
                        }
                        i++;
                    }
                    if (!closed)
                    {
                        throw new ExpressParseError($"token recognition error at: '{text[start..]}'", tokLine, tokCol);
                    }
                    tokens.Add(new Token(TokenType.TripleString, text[start..i], tokLine, tokCol));
                    continue;
                }
                else
                {
                    i++;
                    col++;
                    bool closed = false;
                    while (i < n)
                    {
                        char c = text[i];
                        if (c == '\\')
                        {
                            if (i + 1 >= n)
                                break;
                            if (text[i + 1] == '\n')
                            {
                                line++;
                                col = 0;
                            }
                            else
                            {
                                col += 2;
                            }
                            i += 2;
                            continue;
                        }
                        if (c == '"')
                        {
                            i++;
                            col++;
                            closed = true;
                            break;
                        }
                        if (c == '\n')
                        {
                            line++;
                            col = 0;
                        }
                        else
                        {
                            col++;
                        }
                        i++;
                    }
                    if (!closed)
                    {
                        throw new ExpressParseError($"token recognition error at: '{text[start..]}'", tokLine, tokCol);
                    }
                    tokens.Add(new Token(TokenType.StandardString, text[start..i], tokLine, tokCol));
                    continue;
                }
            }

            // PATH: '$' [a-zA-Z0-9_/]*
            if (ch == '$')
            {
                int start = i;
                i++; col++;
                while (i < n && IsPathChar(text[i]))
                {
                    i++; col++;
                }
                tokens.Add(new Token(TokenType.Path, text[start..i], tokLine, tokCol));
                continue;
            }

            // NUMBER: [+-]? ( [0-9]+ ('.' [0-9]*)? | '.' [0-9]+ ) ([eE] [+-]? [0-9]+)?
            if (IsNumberStart(text, i, n))
            {
                int start = i;
                if (text[i] is '+' or '-')
                {
                    i++; col++;
                }
                if (i < n && char.IsAsciiDigit(text[i]))
                {
                    while (i < n && char.IsAsciiDigit(text[i]))
                    {
                        i++; col++;
                    }
                    if (i < n && text[i] == '.')
                    {
                        i++; col++;
                        while (i < n && char.IsAsciiDigit(text[i]))
                        {
                            i++; col++;
                        }
                    }
                }
                else if (i + 1 < n && text[i] == '.' && char.IsAsciiDigit(text[i + 1]))
                {
                    i++; col++;
                    while (i < n && char.IsAsciiDigit(text[i]))
                    {
                        i++; col++;
                    }
                }

                if (i < n && text[i] is 'e' or 'E')
                {
                    int expPos = i + 1;
                    if (expPos < n && text[expPos] is '+' or '-')
                    {
                        expPos++;
                    }
                    if (expPos < n && char.IsAsciiDigit(text[expPos]))
                    {
                        while (expPos < n && char.IsAsciiDigit(text[expPos]))
                        {
                            expPos++;
                        }
                        col += expPos - i;
                        i = expPos;
                    }
                }

                tokens.Add(new Token(TokenType.Number, text[start..i], tokLine, tokCol));
                continue;
            }

            // IDENTIFIER / BOOLEAN / NULL / PLACEHOLDER: UAX #31
            if (Rune.DecodeFromUtf16(text.AsSpan(i), out var firstRune, out int firstChars) == System.Buffers.OperationStatus.Done &&
                (Uax31.IsXidStart(firstRune) || firstRune.Value == '_'))
            {
                int start = i;
                i += firstChars;
                col++;
                while (i < n &&
                       Rune.DecodeFromUtf16(text.AsSpan(i), out var nextRune, out int nextChars) == System.Buffers.OperationStatus.Done &&
                       Uax31.IsXidContinue(nextRune))
                {
                    i += nextChars;
                    col++;
                }
                string word = text[start..i];
                var type = word switch
                {
                    "true" or "false" => TokenType.Boolean,
                    "null" => TokenType.Null,
                    "_" => TokenType.Placeholder,
                    _ => TokenType.Identifier
                };
                tokens.Add(new Token(type, word, tokLine, tokCol));
                continue;
            }

            throw new ExpressParseError($"token recognition error at: '{ch}'", tokLine, tokCol);
        }

        tokens.Add(new Token(TokenType.Eof, "<EOF>", line, col));
        return tokens;
    }

    private static bool IsNumberStart(string text, int i, int n)
    {
        char ch = text[i];
        if (char.IsAsciiDigit(ch))
            return true;
        if (ch == '.')
            return i + 1 < n && char.IsAsciiDigit(text[i + 1]);
        if (ch is '+' or '-' && i + 1 < n)
        {
            char next = text[i + 1];
            if (char.IsAsciiDigit(next))
                return true;
            if (next == '.' && i + 2 < n && char.IsAsciiDigit(text[i + 2]))
                return true;
        }
        return false;
    }

    private static bool IsPathChar(char c) =>
        char.IsAsciiLetterOrDigit(c) || c is '_' or '/';

    private sealed class ParserState
    {
        private readonly List<Token> _tokens;
        private int _pos;

        public ParserState(List<Token> tokens)
        {
            _tokens = tokens;
        }

        private Token Current => _tokens[_pos];
        private Token Peek(int offset = 1) =>
            _pos + offset < _tokens.Count ? _tokens[_pos + offset] : _tokens[^1];

        private Token Advance()
        {
            var tok = _tokens[_pos];
            if (_pos < _tokens.Count - 1)
                _pos++;
            return tok;
        }

        private Token Expect(TokenType expected, string expectedDesc)
        {
            var cur = Current;
            if (cur.Type != expected)
                throw new ExpressParseError($"mismatched input '{cur.Text}' expecting {expectedDesc}", cur.Line, cur.Column);
            return Advance();
        }

        public List<StatementNode> ParseProgram()
        {
            var statements = new List<StatementNode>();
            while (Current.Type != TokenType.Eof)
            {
                statements.Add(ParseStatement());
            }
            return statements;
        }

        private StatementNode ParseStatement()
        {
            // assignment: (identifier | path) '=' expression
            if (IsIdentifierLike(Current.Type) && Peek(1).Type == TokenType.Equals)
            {
                var idText = ParseIdentifier();
                Advance(); // '='
                var expr = ParseExpression();
                return new AssignmentStatement(idText, IsPathTarget: false, expr);
            }

            if (Current.Type == TokenType.Path && Peek(1).Type == TokenType.Equals)
            {
                var pathTok = Advance();
                Advance(); // '='
                var expr = ParseExpression();
                return new AssignmentStatement(pathTok.Text, IsPathTarget: true, expr);
            }

            var standaloneExpr = ParseExpression();
            return new ExpressionStatement(standaloneExpr);
        }

        private object? ParseExpression()
        {
            var cur = Current;

            // call: '@'? identifier '(' argumentList? ')'
            if (cur.Type == TokenType.At)
            {
                return ParseCall();
            }

            if (IsIdentifierLike(cur.Type) && Peek(1).Type == TokenType.LParen)
            {
                return ParseCall();
            }

            // check: '?' identifier ('(' argumentList? ')')?
            if (cur.Type == TokenType.Question)
            {
                return ParseCheck();
            }

            // path: PATH
            if (cur.Type == TokenType.Path)
            {
                var tok = Advance();
                return new PathNode(NormalizePathToken(tok.Text));
            }

            // array: '[' (expression (',' expression)* ','?)? ']'
            if (cur.Type == TokenType.LBracket)
            {
                return ParseArray();
            }

            // map: '{' (mapEntry (',' mapEntry)* ','?)? '}'
            if (cur.Type == TokenType.LBrace)
            {
                return ParseMap();
            }

            // literal: STRING | NUMBER | BOOLEAN | NULL | PLACEHOLDER
            switch (cur.Type)
            {
                case TokenType.RawTripleString:
                case TokenType.RawString:
                case TokenType.TripleString:
                case TokenType.StandardString:
                    Advance();
                    return DecodeStringToken(cur);
                case TokenType.Number:
                    Advance();
                    return ParseNumber(cur.Text);
                case TokenType.Boolean:
                    Advance();
                    return cur.Text == "true";
                case TokenType.Null:
                    Advance();
                    return null;
                case TokenType.Placeholder:
                    Advance();
                    return new SkippedNode();
                case TokenType.Identifier:
                    Advance();
                    return new VariableNode(cur.Text);
                default:
                    throw new ExpressParseError($"no viable alternative at input '{cur.Text}'", cur.Line, cur.Column);
            }
        }

        private CallNode ParseCall()
        {
            string prefix = "";
            if (Current.Type == TokenType.At)
            {
                Advance();
                prefix = "@";
            }
            string name = prefix + ParseIdentifier();
            Expect(TokenType.LParen, "'('");

            var args = new List<object?>();
            var kwargs = new Dictionary<string, object?>(StringComparer.Ordinal);
            bool seenKeyword = false;

            if (Current.Type != TokenType.RParen)
            {
                ParseArgumentList(name, args, kwargs, ref seenKeyword);
            }

            Expect(TokenType.RParen, "')'");
            return new CallNode(name, args, kwargs);
        }

        private CheckNode ParseCheck()
        {
            Expect(TokenType.Question, "'?'");
            string name = ParseIdentifier();
            var args = new List<object?>();
            var kwargs = new Dictionary<string, object?>(StringComparer.Ordinal);
            bool seenKeyword = false;

            if (Current.Type == TokenType.LParen)
            {
                Advance();
                if (Current.Type != TokenType.RParen)
                {
                    ParseArgumentList(name, args, kwargs, ref seenKeyword);
                }
                Expect(TokenType.RParen, "')'");
            }

            if (kwargs.Count > 0)
            {
                var firstKey = kwargs.Keys.First();
                throw new ExpressValidationError(
                    $"Check '?{name}' does not support keyword argument '{firstKey}='.");
            }

            return new CheckNode(name, args);
        }

        private void ParseArgumentList(
            string callName,
            List<object?> args,
            Dictionary<string, object?> kwargs,
            ref bool seenKeyword)
        {
            while (true)
            {
                if (IsIdentifierLike(Current.Type) && Peek(1).Type == TokenType.Equals)
                {
                    seenKeyword = true;
                    string key = ParseIdentifier();
                    Advance(); // '='
                    var val = ParseExpression();
                    if (kwargs.ContainsKey(key))
                        throw new ExpressValidationError($"Duplicate keyword argument '{key}' in call to '{callName}'.");
                    kwargs[key] = val;
                }
                else
                {
                    if (seenKeyword)
                        throw new ExpressParseError($"Positional argument cannot follow keyword argument in call to '{callName}'.");
                    var val = ParseExpression();
                    args.Add(val);
                }

                if (Current.Type == TokenType.Comma)
                {
                    Advance();
                    if (Current.Type == TokenType.RParen)
                        break;
                }
                else
                {
                    break;
                }
            }
        }

        private List<object?> ParseArray()
        {
            Expect(TokenType.LBracket, "'['");
            var items = new List<object?>();
            while (Current.Type is not (TokenType.RBracket or TokenType.Eof))
            {
                items.Add(ParseExpression());
                if (Current.Type == TokenType.Comma)
                {
                    Advance();
                    if (Current.Type == TokenType.RBracket)
                        break;
                }
                else
                {
                    break;
                }
            }
            Expect(TokenType.RBracket, "']'");
            return items;
        }

        private Dictionary<string, object?> ParseMap()
        {
            Expect(TokenType.LBrace, "'{'");
            var dict = new Dictionary<string, object?>(StringComparer.Ordinal);
            while (Current.Type is not (TokenType.RBrace or TokenType.Eof))
            {
                string key;
                if (IsStringToken(Current.Type))
                {
                    var strTok = Advance();
                    key = DecodeStringToken(strTok);
                }
                else if (IsIdentifierLike(Current.Type))
                {
                    key = ParseIdentifier();
                }
                else
                {
                    throw new ExpressParseError(
                        $"mismatched input '{Current.Text}' expecting map key",
                        Current.Line,
                        Current.Column);
                }

                Expect(TokenType.Colon, "':'");
                var val = ParseExpression();
                dict[key] = val;

                if (Current.Type == TokenType.Comma)
                {
                    Advance();
                    if (Current.Type == TokenType.RBrace)
                        break;
                }
                else
                {
                    break;
                }
            }
            Expect(TokenType.RBrace, "'}'");
            return dict;
        }

        private static bool IsStringToken(TokenType type) =>
            type is TokenType.RawTripleString or TokenType.RawString or TokenType.TripleString or TokenType.StandardString;

        private static bool IsIdentifierLike(TokenType type) =>
            type is TokenType.Identifier or TokenType.Boolean or TokenType.Null or TokenType.Placeholder;

        private string ParseIdentifier()
        {
            var cur = Current;
            if (!IsIdentifierLike(cur.Type))
                throw new ExpressParseError($"mismatched input '{cur.Text}' expecting IDENTIFIER", cur.Line, cur.Column);
            Advance();
            return cur.Text;
        }
    }

    /// <summary>
    /// Strips the leading <c>$</c> sigil from a data-binding path token if present.
    /// </summary>
    /// <param name="raw">The raw path token text.</param>
    /// <returns>The normalized path without the leading <c>$</c>.</returns>
    public static string NormalizePathToken(string raw) =>
        raw.StartsWith('$') ? raw[1..] : raw;

    /// <summary>
    /// Parses a numeric literal token into a <see cref="long"/> or <see cref="double"/>.
    /// </summary>
    /// <param name="text">The numeric literal text.</param>
    /// <returns>A <see cref="long"/> for integer literals, or a <see cref="double"/> for floating-point/scientific literals.</returns>
    public static object ParseNumber(string text)
    {
        if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var dVal) ||
            !double.IsFinite(dVal))
        {
            throw new ExpressParseError($"Number literal {text} is out of range.");
        }

        if (!text.Contains('.') && !text.Contains('e') && !text.Contains('E') &&
            long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var lVal))
        {
            return lVal;
        }

        return dVal;
    }

    private static string DecodeStringToken(Token tok) =>
        tok.Type switch
        {
            TokenType.RawTripleString => tok.Text[4..^3],
            TokenType.RawString => tok.Text[2..^1],
            TokenType.TripleString => UnescapeStandard(tok.Text[3..^3]),
            TokenType.StandardString => UnescapeStandard(tok.Text[1..^1].Trim('\r', '\n')),
            _ => tok.Text
        };

    /// <summary>
    /// Decodes a quoted or raw Express DSL string literal into its unescaped string value.
    /// </summary>
    /// <param name="raw">The raw string literal token including quotes and optional <c>r</c>/<c>R</c> prefix.</param>
    /// <returns>The unescaped string content.</returns>
    public static string UnescapeString(string raw)
    {
        if (raw.Length >= 7 && (raw.StartsWith("r\"\"\"", StringComparison.Ordinal) || raw.StartsWith("R\"\"\"", StringComparison.Ordinal)))
            return raw[4..^3];
        if (raw.Length >= 3 && (raw.StartsWith("r\"", StringComparison.Ordinal) || raw.StartsWith("R\"", StringComparison.Ordinal)))
            return raw[2..^1];
        if (raw.Length >= 6 && raw.StartsWith("\"\"\"", StringComparison.Ordinal))
            return UnescapeStandard(raw[3..^3]);
        if (raw.Length >= 2)
            return UnescapeStandard(raw[1..^1].Trim('\r', '\n'));
        return raw;
    }

    private static string UnescapeStandard(string body)
    {
        if (!body.Contains('\\'))
            return body;

        var sb = new StringBuilder(body.Length);
        int i = 0;
        while (i < body.Length)
        {
            char c = body[i];
            if (c != '\\' || i + 1 >= body.Length)
            {
                sb.Append(c);
                i++;
                continue;
            }
            char next = body[i + 1];
            switch (next)
            {
                case 'n': sb.Append('\n'); i += 2; break;
                case 'r': sb.Append('\r'); i += 2; break;
                case 't': sb.Append('\t'); i += 2; break;
                case '\\': sb.Append('\\'); i += 2; break;
                case '"': sb.Append('"'); i += 2; break;
                default:
                    sb.Append('\\');
                    sb.Append(next);
                    i += 2;
                    break;
            }
        }
        return sb.ToString();
    }
}
