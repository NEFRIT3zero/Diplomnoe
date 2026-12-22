using UnityEngine;

public class Warehouse : Building
{
    [Header("Хранилище")]
    [SerializeField] private int storedResources = 0;

    public int Receive(int amount)
    {
        if (amount <= 0)
            return 0;

        storedResources += amount;
        return amount;
    }
}
