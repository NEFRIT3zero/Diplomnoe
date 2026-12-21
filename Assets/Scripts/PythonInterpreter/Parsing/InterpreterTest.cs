using UnityEngine;
using PythonInterpreter;

public class InterpreterTest : MonoBehaviour
{
    private void Start()
    {
        string code = @"
x = 10
y = 20
if x < y:
    print(x + y)
";

        try
        {
            Lexer lexer = new Lexer(code);
            var tokens = lexer.Tokenize();

            Parser parser = new Parser(tokens);
            var program = parser.Parse();

            Debug.Log("Лексический и синтаксический анализ завершены!");
            Debug.Log($"Количество токенов: {tokens.Count}");
            Debug.Log($"Количество инструкций: {program.Statements.Count}");
        }
        catch (System.Exception exception)
        {
            Debug.LogError(exception);
        }
    }
    }