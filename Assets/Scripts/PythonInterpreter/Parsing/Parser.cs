using System;
using System.Collections.Generic;

namespace PythonInterpreter
{
    public sealed class Parser
    {
        private readonly List<Token> tokens;

        private int position;

        public Parser(List<Token> tokens)
        {
            if (tokens == null)
                throw new ArgumentNullException("tokens");

            this.tokens = tokens;
        }

        public ProgramNode Parse()
        {
            List<StatementNode> statements = new List<StatementNode>();

            SkipNewLines();

            while (!Check(TokenType.EndOfFile))
            {
                if (Check(TokenType.Dedent))
                {
                    throw Error(
                        "Неожиданный конец блока."
                    );
                }

                statements.Add(ParseStatement());

                SkipNewLines();
            }

            return new ProgramNode(statements);
        }

        // -------------------------------------------------
        // ИНСТРУКЦИИ
        // -------------------------------------------------

        private StatementNode ParseStatement()
        {
            if (Match(TokenType.If))
                return ParseIf(Previous());

            if (Match(TokenType.While))
                return ParseWhile(Previous());

            if (Match(TokenType.For))
                return ParseFor(Previous());

            if (Match(TokenType.Def))
                return ParseFunctionDefinition(Previous());

            if (Match(TokenType.Return))
                return ParseReturn(Previous());

            if (Match(TokenType.Pass))
            {
                Token token = Previous();

                ConsumeLineEnd();

                return new PassNode(token.Line);
            }

            return ParseAssignmentOrExpression();
        }

        private StatementNode ParseIf(Token start)
        {
            ExpressionNode condition = ParseExpression();

            Consume(
                TokenType.Colon,
                "После условия if ожидается ':'."
            );

            List<StatementNode> thenBranch = ParseBlock();

            List<StatementNode> elseBranch =
                new List<StatementNode>();

            SkipNewLines();

            if (Match(TokenType.Elif))
            {
                Token elifToken = Previous();

                // elif представляется как вложенный if
                // в альтернативной ветви.
                IfNode nestedIf = (IfNode)ParseIf(elifToken);

                elseBranch.Add(nestedIf);
            }
            else if (Match(TokenType.Else))
            {
                Consume(
                    TokenType.Colon,
                    "После else ожидается ':'."
                );

                elseBranch = ParseBlock();
            }

            return new IfNode(
                condition,
                thenBranch,
                elseBranch,
                start.Line
            );
        }

        private StatementNode ParseWhile(Token start)
        {
            ExpressionNode condition = ParseExpression();

            Consume(
                TokenType.Colon,
                "После условия while ожидается ':'."
            );

            List<StatementNode> body = ParseBlock();

            return new WhileNode(
                condition,
                body,
                start.Line
            );
        }

        private StatementNode ParseFor(Token start)
        {
            Token variable = Consume(
                TokenType.Identifier,
                "После for ожидается имя переменной."
            );

            Consume(
                TokenType.In,
                "После переменной цикла ожидается in."
            );

            ExpressionNode iterable = ParseExpression();

            Consume(
                TokenType.Colon,
                "После выражения цикла ожидается ':'."
            );

            List<StatementNode> body = ParseBlock();

            return new ForNode(
                variable.Lexeme,
                iterable,
                body,
                start.Line
            );
        }

        private StatementNode ParseFunctionDefinition(Token start)
        {
            Token name = Consume(
                TokenType.Identifier,
                "После def ожидается имя функции."
            );

            Consume(
                TokenType.LeftParen,
                "После имени функции ожидается '('."
            );

            List<string> parameters = new List<string>();

            if (!Check(TokenType.RightParen))
            {
                do
                {
                    Token parameter = Consume(
                        TokenType.Identifier,
                        "Ожидается имя параметра."
                    );

                    parameters.Add(parameter.Lexeme);

                } while (Match(TokenType.Comma));
            }

            Consume(
                TokenType.RightParen,
                "Ожидается ')'."
            );

            Consume(
                TokenType.Colon,
                "После объявления функции ожидается ':'."
            );

            List<StatementNode> body = ParseBlock();

            return new FunctionDefinitionNode(
                name.Lexeme,
                parameters,
                body,
                start.Line
            );
        }

        private StatementNode ParseReturn(Token start)
        {
            ExpressionNode value = null;

            if (!Check(TokenType.NewLine) &&
                !Check(TokenType.Dedent) &&
                !Check(TokenType.EndOfFile))
            {
                value = ParseExpression();
            }

            ConsumeLineEnd();

            return new ReturnNode(
                value,
                start.Line
            );
        }

        private StatementNode ParseAssignmentOrExpression()
        {
            int savedPosition = position;

            // Присваивание обычной переменной.
            if (Check(TokenType.Identifier) &&
                CheckNext(TokenType.Assign))
            {
                Token name = Advance();

                Consume(
                    TokenType.Assign,
                    "Ожидается оператор присваивания."
                );

                ExpressionNode value = ParseExpression();

                ConsumeLineEnd();

                return new AssignmentNode(
                    name.Lexeme,
                    value,
                    name.Line
                );
            }

            // Если это не присваивание, возвращаемся
            // к исходной позиции и разбираем выражение.
            position = savedPosition;

            ExpressionNode expression = ParseExpression();

            int line = expression.Line;

            ConsumeLineEnd();

            return new ExpressionStatementNode(
                expression,
                line
            );
        }

        private List<StatementNode> ParseBlock()
        {
            Consume(
                TokenType.NewLine,
                "После ':' ожидается перевод строки."
            );

            SkipNewLines();

            Consume(
                TokenType.Indent,
                "Ожидается блок с отступом."
            );

            List<StatementNode> statements =
                new List<StatementNode>();

            SkipNewLines();

            while (!Check(TokenType.Dedent) &&
                   !Check(TokenType.EndOfFile))
            {
                statements.Add(ParseStatement());

                SkipNewLines();
            }

            Consume(
                TokenType.Dedent,
                "Ожидается завершение блока."
            );

            return statements;
        }

        private void ConsumeLineEnd()
        {
            if (Match(TokenType.NewLine))
            {
                SkipNewLines();
                return;
            }

            if (Check(TokenType.Dedent) ||
                Check(TokenType.EndOfFile))
            {
                return;
            }

            throw Error(
                "Ожидается конец строки."
            );
        }

        // -------------------------------------------------
        // ВЫРАЖЕНИЯ
        // -------------------------------------------------

        private ExpressionNode ParseExpression()
        {
            return ParseOr();
        }

        private ExpressionNode ParseOr()
        {
            ExpressionNode expression = ParseAnd();

            while (Match(TokenType.Or))
            {
                Token op = Previous();

                ExpressionNode right = ParseAnd();

                expression = new BinaryNode(
                    expression,
                    op.Type,
                    right,
                    op.Line
                );
            }

            return expression;
        }

        private ExpressionNode ParseAnd()
        {
            ExpressionNode expression = ParseNot();

            while (Match(TokenType.And))
            {
                Token op = Previous();

                ExpressionNode right = ParseNot();

                expression = new BinaryNode(
                    expression,
                    op.Type,
                    right,
                    op.Line
                );
            }

            return expression;
        }

        private ExpressionNode ParseNot()
        {
            if (Match(TokenType.Not))
            {
                Token op = Previous();

                ExpressionNode operand = ParseNot();

                return new UnaryNode(
                    op.Type,
                    operand,
                    op.Line
                );
            }

            return ParseComparison();
        }

        private ExpressionNode ParseComparison()
        {
            ExpressionNode expression = ParseAddition();

            while (Match(
                TokenType.Equal,
                TokenType.NotEqual,
                TokenType.Less,
                TokenType.LessEqual,
                TokenType.Greater,
                TokenType.GreaterEqual))
            {
                Token op = Previous();

                ExpressionNode right = ParseAddition();

                expression = new BinaryNode(
                    expression,
                    op.Type,
                    right,
                    op.Line
                );
            }

            return expression;
        }

        private ExpressionNode ParseAddition()
        {
            ExpressionNode expression = ParseMultiplication();

            while (Match(
                TokenType.Plus,
                TokenType.Minus))
            {
                Token op = Previous();

                ExpressionNode right = ParseMultiplication();

                expression = new BinaryNode(
                    expression,
                    op.Type,
                    right,
                    op.Line
                );
            }

            return expression;
        }

        private ExpressionNode ParseMultiplication()
        {
            ExpressionNode expression = ParseUnary();

            while (Match(
                TokenType.Multiply,
                TokenType.Divide,
                TokenType.FloorDivide,
                TokenType.Modulo))
            {
                Token op = Previous();

                ExpressionNode right = ParseUnary();

                expression = new BinaryNode(
                    expression,
                    op.Type,
                    right,
                    op.Line
                );
            }

            return expression;
        }

        private ExpressionNode ParseUnary()
        {
            if (Match(TokenType.Minus, TokenType.Plus))
            {
                Token op = Previous();

                ExpressionNode operand = ParseUnary();

                return new UnaryNode(
                    op.Type,
                    operand,
                    op.Line
                );
            }

            return ParsePower();
        }

        private ExpressionNode ParsePower()
        {
            ExpressionNode expression = ParsePostfix();

            // Возведение в степень правоассоциативно:
            // 2 ** 3 ** 2 == 2 ** (3 ** 2).
            if (Match(TokenType.Power))
            {
                Token op = Previous();

                ExpressionNode right = ParseUnary();

                expression = new BinaryNode(
                    expression,
                    op.Type,
                    right,
                    op.Line
                );
            }

            return expression;
        }

        private ExpressionNode ParsePostfix()
        {
            ExpressionNode expression = ParsePrimary();

            while (true)
            {
                if (Match(TokenType.LeftParen))
                {
                    Token callToken = Previous();

                    List<ExpressionNode> arguments =
                        new List<ExpressionNode>();

                    if (!Check(TokenType.RightParen))
                    {
                        do
                        {
                            arguments.Add(ParseExpression());

                        } while (Match(TokenType.Comma));
                    }

                    Consume(
                        TokenType.RightParen,
                        "Ожидается ')' после аргументов."
                    );

                    expression = new CallNode(
                        expression,
                        arguments,
                        callToken.Line
                    );

                    continue;
                }

                if (Match(TokenType.Dot))
                {
                    Token dotToken = Previous();
                    Token member = Consume(
                        TokenType.Identifier,
                        "После '.' ожидается имя свойства или метода."
                    );

                    expression = new MemberAccessNode(
                        expression,
                        member.Lexeme,
                        dotToken.Line
                    );

                    continue;
                }

                if (Match(TokenType.LeftBracket))
                {
                    Token indexToken = Previous();

                    ExpressionNode index = ParseExpression();

                    Consume(
                        TokenType.RightBracket,
                        "Ожидается ']' после индекса."
                    );

                    expression = new IndexNode(
                        expression,
                        index,
                        indexToken.Line
                    );

                    continue;
                }

                break;
            }

            return expression;
        }

        private ExpressionNode ParsePrimary()
        {
            if (Match(TokenType.Number))
            {
                Token token = Previous();

                return new LiteralNode(
                    token.Value,
                    token.Line
                );
            }

            if (Match(TokenType.String))
            {
                Token token = Previous();

                return new LiteralNode(
                    token.Value,
                    token.Line
                );
            }

            if (Match(TokenType.True))
            {
                Token token = Previous();

                return new LiteralNode(
                    true,
                    token.Line
                );
            }

            if (Match(TokenType.False))
            {
                Token token = Previous();

                return new LiteralNode(
                    false,
                    token.Line
                );
            }

            if (Match(TokenType.None))
            {
                Token token = Previous();

                return new LiteralNode(
                    null,
                    token.Line
                );
            }

            if (Match(TokenType.Identifier))
            {
                Token token = Previous();

                return new NameNode(
                    token.Lexeme,
                    token.Line
                );
            }

            if (Match(TokenType.LeftParen))
            {
                ExpressionNode expression = ParseExpression();

                Consume(
                    TokenType.RightParen,
                    "Ожидается ')'."
                );

                return expression;
            }

            if (Match(TokenType.LeftBracket))
                return ParseList(Previous());

            if (Match(TokenType.LeftBrace))
                return ParseDictionary(Previous());

            throw Error(
                "Ожидается выражение."
            );
        }

        private ExpressionNode ParseList(Token start)
        {
            List<ExpressionNode> elements =
                new List<ExpressionNode>();

            if (!Check(TokenType.RightBracket))
            {
                do
                {
                    elements.Add(ParseExpression());

                } while (Match(TokenType.Comma) &&
                         !Check(TokenType.RightBracket));
            }

            Consume(
                TokenType.RightBracket,
                "Ожидается ']' после элементов списка."
            );

            return new ListNode(
                elements,
                start.Line
            );
        }

        private ExpressionNode ParseDictionary(Token start)
        {
            List<ExpressionNode> keys =
                new List<ExpressionNode>();

            List<ExpressionNode> values =
                new List<ExpressionNode>();

            if (!Check(TokenType.RightBrace))
            {
                do
                {
                    ExpressionNode key = ParseExpression();

                    Consume(
                        TokenType.Colon,
                        "После ключа словаря ожидается ':'."
                    );

                    ExpressionNode value = ParseExpression();

                    keys.Add(key);
                    values.Add(value);

                } while (Match(TokenType.Comma) &&
                         !Check(TokenType.RightBrace));
            }

            Consume(
                TokenType.RightBrace,
                "Ожидается '}' после словаря."
            );

            return new DictionaryNode(
                keys,
                values,
                start.Line
            );
        }

        // -------------------------------------------------
        // СЛУЖЕБНЫЕ МЕТОДЫ
        // -------------------------------------------------

        private void SkipNewLines()
        {
            while (Match(TokenType.NewLine))
            {
                // Пропуск пустых строк.
            }
        }

        private bool Match(params TokenType[] types)
        {
            for (int i = 0; i < types.Length; i++)
            {
                if (Check(types[i]))
                {
                    Advance();
                    return true;
                }
            }

            return false;
        }

        private bool Check(TokenType type)
        {
            if (IsAtEnd())
                return type == TokenType.EndOfFile;

            return Peek().Type == type;
        }

        private bool CheckNext(TokenType type)
        {
            if (position + 1 >= tokens.Count)
                return false;

            return tokens[position + 1].Type == type;
        }

        private Token Advance()
        {
            if (!IsAtEnd())
                position++;

            return Previous();
        }

        private bool IsAtEnd()
        {
            return Peek().Type == TokenType.EndOfFile;
        }

        private Token Peek()
        {
            if (position >= tokens.Count)
                return tokens[tokens.Count - 1];

            return tokens[position];
        }

        private Token Previous()
        {
            return tokens[position - 1];
        }

        private Token Consume(
            TokenType type,
            string message)
        {
            if (Check(type))
                return Advance();

            throw Error(message);
        }

        private ParserException Error(string message)
        {
            Token token = Peek();

            return new ParserException(
                message,
                token.Line,
                token.Column
            );
        }
    }

    public sealed class ParserException : Exception
    {
        public int Line { get; private set; }

        public int Column { get; private set; }

        public ParserException(
            string message,
            int line,
            int column)
            : base(
                string.Format(
                    "Ошибка синтаксического анализа ({0}:{1}): {2}",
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