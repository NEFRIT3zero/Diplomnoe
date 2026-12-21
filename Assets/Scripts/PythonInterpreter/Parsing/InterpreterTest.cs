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
            ProgramNode program = parser.Parse();

            Debug.Log("Лексический анализ: " + tokens.Count + " токенов.");
            Debug.Log("Синтаксический анализ: " + program.Statements.Count + " инструкции.");

            Interpreter interpreter = new Interpreter();
            ExecutionResult result = interpreter.Execute(program);

            if (result.Success)
            {
                Debug.Log("Результат выполнения Python-кода:");
                Debug.Log(result.Output);
                Debug.Log("Количество операций: " + result.Steps);
            }
            else
            {
                Debug.LogError(result.Error);
                Debug.Log("Вывод до ошибки: " + result.Output);
            }
        }
        catch (System.Exception exception)
        {
            Debug.LogError(exception);
        }
    }
}