using System;
using System.Collections;
using UnityEngine;
using PythonInterpreter;
using TMPro;

public class TestUnitCore : MonoBehaviour, IGameUnit
{
    [SerializeField] private float moveSpeed = 2f;
    [SerializeField] private int maxStorage = 100;
    [SerializeField] private int miningAmount = 10;
    [SerializeField] private TextMeshPro stored;

    private int storedResources;
    private Building currentBuilding;

    public Building CurrentBuilding { get { return currentBuilding; } }

    private void Start()
    {
        Move("right", 10);
        stored.text = storedResources.ToString();
    }

    public double GetX()
    {
        return transform.position.x;
    }

    public double GetY()
    {
        return transform.position.y;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        Building building = other.GetComponentInParent<Building>();
        if (building != null)
            currentBuilding = building;
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        Building building = other.GetComponentInParent<Building>();
        if (building != null && currentBuilding == building)
            currentBuilding = null;
    }

    public int Mine()
    {
        ResourceMine mine = currentBuilding as ResourceMine;
        if (mine == null)
            throw new InvalidOperationException("Юнит не находится на шахте.");

        int freeSpace = maxStorage - storedResources;
        if (freeSpace <= 0)
            return 0;

        int extracted = mine.Extract(Mathf.Min(miningAmount, freeSpace));
        storedResources += extracted;
        stored.text = storedResources.ToString();
        return extracted;
    }

    public int Unload()
    {
        Warehouse warehouse = currentBuilding as Warehouse;
        if (warehouse == null)
            throw new InvalidOperationException("Юнит не находится на складе.");

        int amount = storedResources;
        if (amount <= 0)
            return 0;

        int received = warehouse.Receive(amount);
        storedResources -= received;
        stored.text = storedResources.ToString();
        return received;
    }

    public void Move(string direction, int distance)
    {
        Move(direction, distance, null);
    }

    // Вариант с callback используется UnityGameApi, чтобы интерпретатор
    // мог продолжить выполнение только после завершения анимации движения.
    public void Move(string direction, int distance, Action onComplete)
    {
        Vector2 destination = transform.position;

        switch (direction.ToLowerInvariant())
        {
            case "up": destination += Vector2.up * distance; break;
            case "down": destination += Vector2.down * distance; break;
            case "left": destination += Vector2.left * distance; break;
            case "right": destination += Vector2.right * distance; break;
            default:
                Debug.LogError("Unknown direction: " + direction);
                if (onComplete != null)
                    onComplete();
                return;
        }

        StartCoroutine(MoveCoroutine(destination, onComplete));
    }

    private IEnumerator MoveCoroutine(Vector2 destination, Action onComplete)
    {
        while (Vector2.Distance(transform.position, destination) > 0.01f)
        {
            transform.position = Vector2.MoveTowards(
                transform.position,
                destination,
                moveSpeed * Time.deltaTime);

            yield return null;
        }

        transform.position = destination;

        if (onComplete != null)
            onComplete();
    }
}