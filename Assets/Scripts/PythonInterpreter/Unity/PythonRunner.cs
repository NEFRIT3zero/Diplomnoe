using System;
using System.Collections;
using System.Text;
using System.Threading;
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

    [Header("Execution Controls")]
    [SerializeField] private Button pauseButton;
    [SerializeField] private Button resumeButton;
    [SerializeField] private Button stopButton;

    private bool isRunning;
    private ExecutionController executionController;

    private void OnEnable()
    {
        if (runButton != null)
            runButton.onClick.AddListener(RunCode);

        if (pauseButton != null)
            pauseButton.onClick.AddListener(PauseExecution);

        if (resumeButton != null)
            resumeButton.onClick.AddListener(ResumeExecution);

        if (stopButton != null)
            stopButton.onClick.AddListener(StopExecution);

        UpdateButtons();
    }

    private void OnDisable()
    {
        if (runButton != null)
            runButton.onClick.RemoveListener(RunCode);

        if (pauseButton != null)
            pauseButton.onClick.RemoveListener(PauseExecution);

        if (resumeButton != null)
            resumeButton.onClick.RemoveListener(ResumeExecution);

        if (stopButton != null)
            stopButton.onClick.RemoveListener(StopExecution);

        // Если объект интерфейса отключили во время выполнения,
        // рабочий поток всё равно должен получить запрос отмены.
        executionController?.Stop();
        if (gameApi != null)
            gameApi.ProcessPendingCalls();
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

    public void PauseExecution()
    {
        executionController?.Pause();
        UpdateButtons();
    }

    public void ResumeExecution()
    {
        executionController?.Resume();
        UpdateButtons();
    }

    public void StopExecution()
    {
        executionController?.Stop();
        UpdateButtons();
    }

    private void UpdateButtons()
    {
        bool running = isRunning;
        bool paused = executionController != null && executionController.IsPaused;
        bool stopped = executionController != null && executionController.IsStopped;

        if (runButton != null)
            runButton.interactable = !running;

        if (pauseButton != null)
            pauseButton.interactable = running && !paused && !stopped;

        if (resumeButton != null)
            resumeButton.interactable = running && paused && !stopped;

        if (stopButton != null)
            stopButton.interactable = running && !stopped;
    }

    private IEnumerator RunCodeCoroutine(string code)
    {
        isRunning = true;

        ExecutionController controller = new ExecutionController();
        executionController = controller;
        if (gameApi != null)
            gameApi.SetExecutionController(controller);

        if (!string.IsNullOrEmpty(outputText.text))
            outputText.text += "\n";

        outputText.text += "Выполнение...";
        UpdateButtons();

        Task<ExecutionResult> executionTask = Task.Run(() =>
        {
            Lexer lexer = new Lexer(code);
            var tokens = lexer.Tokenize();

            Parser parser = new Parser(tokens);
            ProgramNode program = parser.Parse();

            Interpreter interpreter = new Interpreter(
                new InterpreterOptions(),
                gameApi,
                controller
            );

            return interpreter.Execute(program);
        });

        // Если объект интерфейса уничтожат или отключат, корутина может
        // перестать обслуживать задачу. Освобождаем контроллер после
        // фактического завершения рабочего потока и в этом случае.
        executionTask.ContinueWith(
            _ => controller.Dispose(),
            CancellationToken.None,
            TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default
        );

        while (!executionTask.IsCompleted)
        {
            // Очередь Unity API обслуживается и во время паузы:
            // это позволяет завершить уже начатый вызов игрового API.
            if (gameApi != null)
                gameApi.ProcessPendingCalls();

            yield return null;
        }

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
                outputText.text += "\n" + message;
        }
        catch (OperationCanceledException)
        {
            outputText.text += "\nВыполнение остановлено.";
        }
        catch (Exception exception)
        {
            outputText.text += "\nОшибка:\n" + exception.Message;
            Debug.LogException(exception);
        }
        finally
        {
            isRunning = false;

            if (gameApi != null)
                gameApi.SetExecutionController(null);

            if (ReferenceEquals(executionController, controller))
                executionController = null;

            controller.Dispose();
            UpdateButtons();
        }
    }
}