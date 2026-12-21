using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace PythonInterpreter
{
    public sealed class Lexer
    {
        private readonly string source;

        private readonly List<Token> tokens =
            new List<Token>();

        private readonly Stack<int> indentationStack =
            new Stack<int>();

        private int position;
        private int line = 1;
        private int column = 1;

        private bool atLineStart = true;

        private static readonly Dictionary<string, TokenType>
            Keywords = new Dictionary<string, TokenType>
        {
            { "if", TokenType.If },
            { "elif", TokenType.Elif },
            { "else", TokenType.Else },
            { "while", TokenType.While },
            { "for", TokenType.For },
            { "in", TokenType.In },
            { "def", TokenType.Def },
            { "return", TokenType.Return },
            { "pass", TokenType.Pass },
            { "and", TokenType.And },
            { "or", TokenType.Or },
            { "not", TokenType.Not },
            { "True", TokenType.True },
            { "False", TokenType.False },
            { "None", TokenType.None }
        };

        public Lexer(string source)
        {
            this.source = source ?? string.Empty;
            indentationStack.Push(0);
        }

        public List<Token> Tokenize()
        {
            while (!IsAtEnd())
            {
                if (atLineStart)
                {
                    ProcessIndentation();

                    if (IsAtEnd())
                        break;

                    if (Peek() == '\n')
                    {
                        Advance();
                        line++;
                        column = 1;
                        atLineStart = true;
                        continue;
                    }

                    if (Peek() == '#')
                    {
                        SkipComment();
                        continue;
                    }

                    if (IsAtEnd())
                        break;
                }

                char current = Peek();

                if (current == ' ' || current == '\t')
                {
                    Advance();
                    continue;
                }

                if (current == '\r')
                {
                    Advance();
                    continue;
                }

                if (current == '\n')
                {
                    int tokenLine = line;
                    int tokenColumn = column;

                    Advance();

                    AddToken(
                        TokenType.NewLine,
                        "\\n",
                        null,
                        tokenLine,
                        tokenColumn
                    );

                    line++;
                    column = 1;
                    atLineStart = true;
                    continue;
                }

                if (current == '#')
                {
                    SkipComment();
                    continue;
                }

                if (char.IsDigit(current))
                {
                    ReadNumber();
                    continue;
                }

                if (char.IsLetter(current) || current == '_')
                {
                    ReadIdentifier();
                    continue;
                }

                if (current == '"' || current == '\'')
                {
                    ReadString();
                    continue;
                }

                ReadOperator();
            }

            AddFinalTokens();

            return tokens;
        }

        private void ProcessIndentation()
        {
            if (!atLineStart)
                return;

            int indentation = 0;

            while (!IsAtEnd())
            {
                char current = Peek();

                if (current == ' ')
                {
                    indentation++;
                    Advance();
                }
                else if (current == '\t')
                {
                    // Табуляция считается равной 4 пробелам.
                    indentation += 4;
                    Advance();
                }
                else
                {
                    break;
                }
            }

            // Пустая строка или комментарий
            // не изменяют уровень отступа.
            if (IsAtEnd() ||
                Peek() == '\n' ||
                Peek() == '\r' ||
                Peek() == '#')
            {
                atLineStart = false;
                return;
            }

            int currentIndentation = indentationStack.Peek();

            if (indentation > currentIndentation)
            {
                indentationStack.Push(indentation);

                AddToken(
                    TokenType.Indent,
                    "<INDENT>",
                    null,
                    line,
                    column
                );
            }
            else if (indentation < currentIndentation)
            {
                while (indentationStack.Count > 1 &&
                       indentation < indentationStack.Peek())
                {
                    indentationStack.Pop();

                    AddToken(
                        TokenType.Dedent,
                        "<DEDENT>",
                        null,
                        line,
                        column
                    );
                }

                if (indentation != indentationStack.Peek())
                {
                    throw new LexerException(
                        "Некорректный уровень отступа.",
                        line,
                        column
                    );
                }
            }

            atLineStart = false;
        }

        private void ReadNumber()
        {
            int startPosition = position;
            int startColumn = column;
            int startLine = line;

            while (char.IsDigit(Peek()))
                Advance();

            // Дробная часть.
            if (Peek() == '.' && char.IsDigit(PeekNext()))
            {
                Advance();

                while (char.IsDigit(Peek()))
                    Advance();
            }

            // Экспоненциальная запись.
            if (Peek() == 'e' || Peek() == 'E')
            {
                Advance();

                if (Peek() == '+' || Peek() == '-')
                    Advance();

                if (!char.IsDigit(Peek()))
                {
                    throw new LexerException(
                        "Некорректная экспоненциальная запись числа.",
                        startLine,
                        startColumn
                    );
                }

                while (char.IsDigit(Peek()))
                    Advance();
            }

            string lexeme = source.Substring(
                startPosition,
                position - startPosition
            );

            double value;

            if (!double.TryParse(
                lexeme,
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out value))
            {
                throw new LexerException(
                    "Некорректное числовое значение.",
                    startLine,
                    startColumn
                );
            }

            AddToken(
                TokenType.Number,
                lexeme,
                value,
                startLine,
                startColumn
            );
        }

        private void ReadIdentifier()
        {
            int startPosition = position;
            int startColumn = column;
            int startLine = line;

            while (char.IsLetterOrDigit(Peek()) ||
                   Peek() == '_')
            {
                Advance();
            }

            string lexeme = source.Substring(
                startPosition,
                position - startPosition
            );

            TokenType type;

            if (Keywords.TryGetValue(lexeme, out type))
            {
                object value = null;

                if (type == TokenType.True)
                    value = true;
                else if (type == TokenType.False)
                    value = false;

                AddToken(
                    type,
                    lexeme,
                    value,
                    startLine,
                    startColumn
                );
            }
            else
            {
                AddToken(
                    TokenType.Identifier,
                    lexeme,
                    lexeme,
                    startLine,
                    startColumn
                );
            }
        }

        private void ReadString()
        {
            int startColumn = column;
            int startLine = line;

            char quote = Advance();

            StringBuilder builder = new StringBuilder();

            while (!IsAtEnd() && Peek() != quote)
            {
                char current = Advance();

                if (current == '\n')
                {
                    throw new LexerException(
                        "Перенос строки внутри строкового литерала не поддерживается.",
                        startLine,
                        startColumn
                    );
                }

                if (current == '\\')
                {
                    if (IsAtEnd())
                        break;

                    char escaped = Advance();

                    switch (escaped)
                    {
                        case 'n':
                            builder.Append('\n');
                            break;

                        case 't':
                            builder.Append('\t');
                            break;

                        case 'r':
                            builder.Append('\r');
                            break;

                        case '\\':
                            builder.Append('\\');
                            break;

                        case '\'':
                            builder.Append('\'');
                            break;

                        case '"':
                            builder.Append('"');
                            break;

                        default:
                            throw new LexerException(
                                "Неизвестная escape-последовательность: \\" +
                                escaped,
                                line,
                                column
                            );
                    }
                }
                else
                {
                    builder.Append(current);
                }
            }

            if (IsAtEnd())
            {
                throw new LexerException(
                    "Незакрытая строка.",
                    startLine,
                    startColumn
                );
            }

            Advance();

            string value = builder.ToString();

            AddToken(
                TokenType.String,
                value,
                value,
                startLine,
                startColumn
            );
        }

        private void ReadOperator()
        {
            int startColumn = column;
            int startLine = line;

            char current = Advance();

            switch (current)
            {
                case '+':
                    AddSimple(TokenType.Plus, "+", startLine, startColumn);
                    break;

                case '-':
                    AddSimple(TokenType.Minus, "-", startLine, startColumn);
                    break;

                case '*':
                    if (Match('*'))
                        AddSimple(TokenType.Power, "**", startLine, startColumn);
                    else
                        AddSimple(TokenType.Multiply, "*", startLine, startColumn);
                    break;

                case '/':
                    if (Match('/'))
                        AddSimple(TokenType.FloorDivide, "//", startLine, startColumn);
                    else
                        AddSimple(TokenType.Divide, "/", startLine, startColumn);
                    break;

                case '%':
                    AddSimple(TokenType.Modulo, "%", startLine, startColumn);
                    break;

                case '=':
                    if (Match('='))
                        AddSimple(TokenType.Equal, "==", startLine, startColumn);
                    else
                        AddSimple(TokenType.Assign, "=", startLine, startColumn);
                    break;

                case '!':
                    if (Match('='))
                        AddSimple(TokenType.NotEqual, "!=", startLine, startColumn);
                    else
                        throw UnexpectedCharacter('!', startLine, startColumn);
                    break;

                case '<':
                    if (Match('='))
                        AddSimple(TokenType.LessEqual, "<=", startLine, startColumn);
                    else
                        AddSimple(TokenType.Less, "<", startLine, startColumn);
                    break;

                case '>':
                    if (Match('='))
                        AddSimple(TokenType.GreaterEqual, ">=", startLine, startColumn);
                    else
                        AddSimple(TokenType.Greater, ">", startLine, startColumn);
                    break;

                case '(':
                    AddSimple(TokenType.LeftParen, "(", startLine, startColumn);
                    break;

                case ')':
                    AddSimple(TokenType.RightParen, ")", startLine, startColumn);
                    break;

                case '[':
                    AddSimple(TokenType.LeftBracket, "[", startLine, startColumn);
                    break;

                case ']':
                    AddSimple(TokenType.RightBracket, "]", startLine, startColumn);
                    break;

                case '{':
                    AddSimple(TokenType.LeftBrace, "{", startLine, startColumn);
                    break;

                case '}':
                    AddSimple(TokenType.RightBrace, "}", startLine, startColumn);
                    break;

                case ',':
                    AddSimple(TokenType.Comma, ",", startLine, startColumn);
                    break;

                case ':':
                    AddSimple(TokenType.Colon, ":", startLine, startColumn);
                    break;

                case '.':
                    AddSimple(TokenType.Dot, ".", startLine, startColumn);
                    break;

                default:
                    throw UnexpectedCharacter(
                        current,
                        startLine,
                        startColumn
                    );
            }
        }

        private void SkipComment()
        {
            while (!IsAtEnd() && Peek() != '\n')
                Advance();
        }

        private void AddFinalTokens()
        {
            // Если последняя строка не закончилась переводом строки,
            // добавляем NewLine.
            if (tokens.Count > 0 &&
                tokens[tokens.Count - 1].Type != TokenType.NewLine &&
                tokens[tokens.Count - 1].Type != TokenType.Dedent)
            {
                AddToken(
                    TokenType.NewLine,
                    "\\n",
                    null,
                    line,
                    column
                );
            }

            while (indentationStack.Count > 1)
            {
                indentationStack.Pop();

                AddToken(
                    TokenType.Dedent,
                    "<DEDENT>",
                    null,
                    line,
                    column
                );
            }

            AddToken(
                TokenType.EndOfFile,
                "<EOF>",
                null,
                line,
                column
            );
        }

        private void AddSimple(
            TokenType type,
            string lexeme,
            int tokenLine,
            int tokenColumn)
        {
            AddToken(
                type,
                lexeme,
                null,
                tokenLine,
                tokenColumn
            );
        }

        private void AddToken(
            TokenType type,
            string lexeme,
            object value,
            int tokenLine,
            int tokenColumn)
        {
            tokens.Add(
                new Token(
                    type,
                    lexeme,
                    value,
                    tokenLine,
                    tokenColumn
                )
            );
        }

        private LexerException UnexpectedCharacter(
            char character,
            int errorLine,
            int errorColumn)
        {
            return new LexerException(
                "Неизвестный символ: '" + character + "'.",
                errorLine,
                errorColumn
            );
        }

        private bool Match(char expected)
        {
            if (IsAtEnd() || Peek() != expected)
                return false;

            Advance();
            return true;
        }

        private char Peek()
        {
            if (IsAtEnd())
                return '\0';

            return source[position];
        }

        private char PeekNext()
        {
            if (position + 1 >= source.Length)
                return '\0';

            return source[position + 1];
        }

        private char Advance()
        {
            char current = source[position];

            position++;
            column++;

            return current;
        }

        private bool IsAtEnd()
        {
            return position >= source.Length;
        }
    }

    public sealed class LexerException : Exception
    {
        public int Line { get; private set; }

        public int Column { get; private set; }

        public LexerException(
            string message,
            int line,
            int column)
            : base(
                string.Format(
                    "Ошибка лексического анализа ({0}:{1}): {2}",
                    line,
                    column,
                    message
                ))
        {
            Line = line;
            Column = column;
        }
    }
}