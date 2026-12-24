using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;

[DisallowMultipleComponent]
public class GameTaskManager : MonoBehaviour
{
    public enum ObjectiveType { MineResources, DeliverResources }

    [Serializable]
    public class TaskObjective
    {
        public ObjectiveType type;
        [Tooltip("Идентификатор здания из UnityGameApi.")]
        public string buildingId;
        [Min(1)] public int requiredAmount = 30;
        [NonSerialized] public int currentAmount;
        public bool IsCompleted { get { return currentAmount >= requiredAmount; } }
    }

    [Serializable]
    public class TaskDefinition
    {
        public string title;
        [TextArea(2, 4)] public string description;
        public List<TaskObjective> objectives = new List<TaskObjective>();
    }

    [Header("Задания")]
    [SerializeField] private List<TaskDefinition> tasks = new List<TaskDefinition>();
    [Header("Интерфейс (необязательно)")]
    [SerializeField] private TMP_Text taskText;

    private UnityGameApi gameApi;
    private int currentTaskIndex;
    private bool allTasksCompleted;

    public int CurrentTaskIndex { get { return currentTaskIndex; } }
    public bool AllTasksCompleted { get { return allTasksCompleted; } }

    private void Awake()
    {
        gameApi = GetComponent<UnityGameApi>();
        if (taskText == null)
        {
            GameObject textObject = GameObject.Find("TaskText");
            if (textObject != null)
                taskText = textObject.GetComponent<TMP_Text>();
        }
        if (tasks.Count == 0)
            CreateExampleTasks();
    }

    private void OnEnable()
    {
        if (gameApi == null)
            gameApi = GetComponent<UnityGameApi>();
        if (gameApi != null)
        {
            gameApi.ResourcesMined += HandleResourcesMined;
            gameApi.ResourcesDelivered += HandleResourcesDelivered;
        }
    }

    private void OnDisable()
    {
        if (gameApi != null)
        {
            gameApi.ResourcesMined -= HandleResourcesMined;
            gameApi.ResourcesDelivered -= HandleResourcesDelivered;
        }
    }

    private void Start() { RefreshUI(); }

    private void CreateExampleTasks()
    {
        tasks.Add(new TaskDefinition {
            title = "Первые поставки",
            description = "Добудьте ресурсы из двух шахт и доставьте их на склад.",
            objectives = new List<TaskObjective> {
                NewObjective(ObjectiveType.MineResources, "mine1", 30),
                NewObjective(ObjectiveType.MineResources, "mine2", 30),
                NewObjective(ObjectiveType.DeliverResources, "warehouse1", 60)
            }
        });
        tasks.Add(new TaskDefinition {
            title = "Увеличение запасов",
            description = "Доставьте на склад ещё 100 единиц ресурсов.",
            objectives = new List<TaskObjective> {
                NewObjective(ObjectiveType.DeliverResources, "warehouse1", 100)
            }
        });
        tasks.Add(new TaskDefinition {
            title = "Снабжение базы",
            description = "Добудьте ресурсы из обеих шахт и доставьте 80 единиц на склад.",
            objectives = new List<TaskObjective> {
                NewObjective(ObjectiveType.MineResources, "mine1", 40),
                NewObjective(ObjectiveType.MineResources, "mine2", 40),
                NewObjective(ObjectiveType.DeliverResources, "warehouse1", 80)
            }
        });
    }

    private static TaskObjective NewObjective(ObjectiveType type, string id, int amount)
    {
        return new TaskObjective { type = type, buildingId = id, requiredAmount = amount };
    }

    private void HandleResourcesMined(string id, int amount)
    {
        ApplyProgress(ObjectiveType.MineResources, id, amount);
    }

    private void HandleResourcesDelivered(string id, int amount)
    {
        ApplyProgress(ObjectiveType.DeliverResources, id, amount);
    }

    private void ApplyProgress(ObjectiveType type, string id, int amount)
    {
        if (allTasksCompleted || amount <= 0 || currentTaskIndex >= tasks.Count)
            return;

        TaskDefinition task = tasks[currentTaskIndex];
        bool changed = false;
        foreach (TaskObjective objective in task.objectives)
        {
            if (objective.type != type || objective.buildingId != id || objective.IsCompleted)
                continue;
            objective.currentAmount = Mathf.Min(objective.requiredAmount, objective.currentAmount + amount);
            changed = true;
        }

        if (!changed)
            return;

        if (IsCurrentTaskCompleted())
        {
            currentTaskIndex++;
            allTasksCompleted = currentTaskIndex >= tasks.Count;
        }
        RefreshUI();
    }

    private bool IsCurrentTaskCompleted()
    {
        if (currentTaskIndex >= tasks.Count || tasks[currentTaskIndex].objectives.Count == 0)
            return false;
        foreach (TaskObjective objective in tasks[currentTaskIndex].objectives)
            if (!objective.IsCompleted)
                return false;
        return true;
    }

    private void RefreshUI()
    {
        if (taskText == null)
            return;
        if (allTasksCompleted)
        {
            taskText.text = "Все задания выполнены!\nБаза обеспечена ресурсами.";
            return;
        }
        if (currentTaskIndex >= tasks.Count)
        {
            taskText.text = "Нет доступных заданий.";
            return;
        }

        TaskDefinition task = tasks[currentTaskIndex];
        StringBuilder text = new StringBuilder();
        text.AppendLine(task.title);
        text.AppendLine(task.description);
        text.AppendLine();
        foreach (TaskObjective objective in task.objectives)
        {
            string action = objective.type == ObjectiveType.MineResources ? "Добыть" : "Доставить";
            text.Append(action).Append(" (").Append(objective.buildingId).Append("): ")
                .Append(objective.currentAmount).Append(" / ").Append(objective.requiredAmount).AppendLine();
        }
        text.AppendLine();
        text.Append("Задание ").Append(currentTaskIndex + 1).Append(" из ").Append(tasks.Count);
        taskText.text = text.ToString();
    }
}