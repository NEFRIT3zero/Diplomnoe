using System;
using System.Collections;
using UnityEngine;
using PythonInterpreter;

public class TestUnitCore : MonoBehaviour, IGameUnit
{
    [SerializeField] private float moveSpeed = 2f;
    [SerializeField] private int maxStorage = 100;
    [SerializeField] private int miningAmount = 10;

    private int storedResources;
    private Building currentBuilding;

    private void Start()
    {
        Move("right", 10);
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
        return received;
    }

    public void Move(string direction, int distance)
    {
        Vector2 target = transform.position;

        switch (direction.ToLower())
        {
            case "up": target += Vector2.up * distance; break;
            case "down": target += Vector2.down * distance; break;
            case "left": target += Vector2.left * distance; break;
            case "right": target += Vector2.right * distance; break;
            default: Debug.LogError("Unknown direction: " + direction); return;
        }

        StartCoroutine(MoveCorutine(target));

    }

    private IEnumerator MoveCorutine(Vector2 target)
    {
        while (Vector3.Distance(transform.position, target) > 0.01f)
        {
            transform.position = Vector2.MoveTowards(transform.position, target, moveSpeed);
            yield return null;
        }

        transform.position = target;
    }

}
