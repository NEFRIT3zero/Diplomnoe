using System;
using System.Collections.Generic;

namespace PythonInterpreter
{
    public static class ParserTest
    {
        public static void Run()
        {
            string source = @"
                def calculate(a, b):
                    result = a + b * 2

                    if result > 10:
                        print(""Result is greater than 10"")
                    else:
                        print(""Result is less than or equal to 10"")

                    return result

                numbers = [1, 2, 3]

                for number in numbers:
                    print(number)

                answer = calculate(5, 10)
                print(answer)
                ";

            try
            {
                // Этап 1. Лексический анализ.
                Lexer lexer = new Lexer(source);

                List<Token> tokens = lexer.Tokenize();

                Console.WriteLine("=== TOKENS ===");

                foreach (Token token in tokens)
                {
                    Console.WriteLine(token);
                }

                // Этап 2. Синтаксический анализ.
                Parser parser = new Parser(tokens);

                ProgramNode program = parser.Parse();

                Console.WriteLine("=== PARSER ===");

                Console.WriteLine(
                    "Количество инструкций верхнего уровня: " +
                    program.Statements.Count
                );

                Console.WriteLine(
                    "Синтаксический анализ завершён успешно."
                );
            }
            catch (LexerException exception)
            {
                Console.WriteLine(exception.Message);
            }
            catch (ParserException exception)
            {
                Console.WriteLine(exception.Message);
            }
            catch (Exception exception)
            {
                Console.WriteLine(
                    "Необработанная ошибка: " + exception.Message
                );
            }
        }
    }
}