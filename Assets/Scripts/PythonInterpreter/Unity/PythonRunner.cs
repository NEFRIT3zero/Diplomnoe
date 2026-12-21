
using System;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using PythonInterpreter;

public class PythonRunner : MonoBehaviour
{
    [Header("UI Elements")]
    [SerializeField] private TMP_InputField codeInput;
    [SerializeField] private TMP_Text outputText;
    [SerializeField] private Button runButton;
    [SerializeField] private UnityGameApi gameApi;

    private void OnEnable()
    {
        if (runButton != null)
            runButton.onClick.AddListener(RunCode);
    }

    private void OnDisable()
    {
        if (runButton != null)
            runButton.onClick.RemoveListener(RunCode);
    }

    public void RunCode()
    {
        if (codeInput == null || outputText == null)
        {
            Debug.LogError("Не назначены элементы интерфейса!");
            return;
        }

        string code = codeInput.text;

        outputText.text = "Выполнение...";

        try
        {
            // 1. Лексический анализ
            Lexer lexer = new Lexer(code);
            var tokens = lexer.Tokenize();

            // 2. Синтаксический анализ
            Parser parser = new Parser(tokens);
            ProgramNode program = parser.Parse();

            // 3. Выполнение программы
            Interpreter interpreter = new Interpreter(new InterpreterOptions(), gameApi);
            ExecutionResult result = interpreter.Execute(program);

            // 4. Отображение результата
            StringBuilder message = new StringBuilder();

            if (!string.IsNullOrEmpty(result.Output))
                message.Append(result.Output);

            if (!result.Success)
            {
                if (message.Length > 0)
                    message.AppendLine();

                message.AppendLine("Ошибка:");
                message.Append(result.Error);
            }
            else
            {
                if (message.Length == 0)
                    message.AppendLine("Программа выполнена успешно.");

                message.AppendLine();
                message.Append("Выполнено операций: ");
                message.Append(result.Steps);
            }

            outputText.text = message.ToString();
        }
        catch (Exception exception)
        {
            outputText.text = "Ошибка:\n" + exception.Message;
            Debug.LogException(exception);
        }
    }
}
