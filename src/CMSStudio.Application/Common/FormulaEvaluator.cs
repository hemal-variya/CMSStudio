using System.Globalization;

namespace CMSStudio.Application.Common;

/// <summary>
/// Safe, side-effect-free recursive-descent arithmetic evaluator for Dynamic CRM Formula fields.
/// Supports numeric literals, field references in brackets e.g. [quantity] * [unit_price],
/// parentheses, and operators +, -, *, /. Never executes arbitrary code or SQL.
/// </summary>
public static class FormulaEvaluator
{
    public static decimal? Evaluate(string? expression, IDictionary<string, decimal> variables)
    {
        if (string.IsNullOrWhiteSpace(expression))
            return null;

        try
        {
            var tokens = Tokenize(expression, variables);
            if (tokens.Count == 0)
                return null;
            var parser = new Parser(tokens);
            var result = parser.ParseExpression();
            return parser.IsAtEnd ? Math.Round(result, 4) : null;
        }
        catch
        {
            return null;
        }
    }

    private enum TokenType { Number, Plus, Minus, Star, Slash, LParen, RParen }
    private readonly record struct Token(TokenType Type, decimal Value = 0);

    private static List<Token> Tokenize(string expr, IDictionary<string, decimal> vars)
    {
        var tokens = new List<Token>();
        int i = 0;
        while (i < expr.Length)
        {
            var ch = expr[i];
            if (char.IsWhiteSpace(ch)) { i++; continue; }

            switch (ch)
            {
                case '+': tokens.Add(new(TokenType.Plus)); i++; break;
                case '-': tokens.Add(new(TokenType.Minus)); i++; break;
                case '*': tokens.Add(new(TokenType.Star)); i++; break;
                case '/': tokens.Add(new(TokenType.Slash)); i++; break;
                case '(': tokens.Add(new(TokenType.LParen)); i++; break;
                case ')': tokens.Add(new(TokenType.RParen)); i++; break;
                case '[':
                    var close = expr.IndexOf(']', i + 1);
                    if (close <= i + 1) throw new FormatException("Invalid field reference.");
                    var key = expr[(i + 1)..close].Trim().ToLowerInvariant();
                    var val = vars.TryGetValue(key, out var found) ? found : 0m;
                    tokens.Add(new(TokenType.Number, val));
                    i = close + 1;
                    break;
                default:
                    if (char.IsDigit(ch) || ch == '.')
                    {
                        var start = i;
                        while (i < expr.Length && (char.IsDigit(expr[i]) || expr[i] == '.')) i++;
                        if (!decimal.TryParse(expr[start..i], NumberStyles.Number, CultureInfo.InvariantCulture, out var num))
                            throw new FormatException("Invalid number.");
                        tokens.Add(new(TokenType.Number, num));
                    }
                    else
                    {
                        throw new FormatException($"Unexpected character '{ch}'.");
                    }
                    break;
            }
        }
        return tokens;
    }

    private sealed class Parser(List<Token> tokens)
    {
        private int _pos;
        public bool IsAtEnd => _pos >= tokens.Count;
        private Token Current => tokens[_pos];

        public decimal ParseExpression()
        {
            var left = ParseTerm();
            while (!IsAtEnd && (Current.Type == TokenType.Plus || Current.Type == TokenType.Minus))
            {
                var op = Current.Type;
                _pos++;
                var right = ParseTerm();
                left = op == TokenType.Plus ? left + right : left - right;
            }
            return left;
        }

        private decimal ParseTerm()
        {
            var left = ParseFactor();
            while (!IsAtEnd && (Current.Type == TokenType.Star || Current.Type == TokenType.Slash))
            {
                var op = Current.Type;
                _pos++;
                var right = ParseFactor();
                left = op == TokenType.Star
                    ? left * right
                    : (right == 0 ? 0 : left / right);
            }
            return left;
        }

        private decimal ParseFactor()
        {
            if (IsAtEnd) throw new FormatException("Unexpected end of expression.");

            if (Current.Type == TokenType.Minus)
            {
                _pos++;
                return -ParseFactor();
            }

            if (Current.Type == TokenType.Plus)
            {
                _pos++;
                return ParseFactor();
            }

            if (Current.Type == TokenType.LParen)
            {
                _pos++;
                var inner = ParseExpression();
                if (IsAtEnd || Current.Type != TokenType.RParen)
                    throw new FormatException("Missing closing parenthesis.");
                _pos++;
                return inner;
            }

            if (Current.Type == TokenType.Number)
            {
                var val = Current.Value;
                _pos++;
                return val;
            }

            throw new FormatException("Unexpected token.");
        }
    }
}
