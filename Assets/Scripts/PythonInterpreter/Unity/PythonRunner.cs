using System;
using System.Collections;
using System.Text;
using System.Threading.Tasks;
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

    private bool isRunning;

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
        if (isRunning)
            return;

        if (codeInput == null || outputText == null)
        {
            Debug.LogError("Не назначены элементы интерфейса!");
            return;
        }

        StartCoroutine(RunCodeCoroutine(codeInput.text));
    }

    private IEnumerator RunCodeCoroutine(string code)
    {
        isRunning = true;
        if (runButton != null)
            runButton.interactable = false;

        if (!string.IsNullOrEmpty(outputText.text))
            outputText.text += "\n";

        outputText.text += "Выполнение...";

        Task<ExecutionResult> executionTask = Task.Run(() =>
        {
            Lexer lexer = new Lexer(code);
            var tokens = lexer.Tokenize();

            Parser parser = new Parser(tokens);
            ProgramNode program = parser.Parse();

            Interpreter interpreter = new Interpreter(new InterpreterOptions(), gameApi);
            return interpreter.Execute(program);
        });

        while (!executionTask.IsCompleted)
        {
            // Интерпретатор выполняется в рабочем потоке.
            // Unity API вызывается только здесь, в главном потоке.
            if (gameApi != null)
                gameApi.ProcessPendingCalls();

            yield return null;
        }

        // Обрабатываем запросы, которые могли попасть в очередь одновременно
        // с завершением интерпретатора.
        if (gameApi != null)
            gameApi.ProcessPendingCalls();

        try
        {
            ExecutionResult result = executionTask.GetAwaiter().GetResult();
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

            if (message.Length > 0)
            {
                outputText.text += "\n" + message.ToString();
            }
        }
        catch (Exception exception)
        {
            outputText.text += "\nОшибка:\n" + exception.Message;
            Debug.LogException(exception);
        }
        finally
        {
            isRunning = false;
            if (runButton != null)
                runButton.interactable = true;
        }
    }
}