using TMPro;
using UnityEngine;

public class Warehouse : Building
{
    [Header("Хранилище")]
    [SerializeField] private int storedResources = 0;
    [SerializeField] private TextMeshPro resText;

    private void Start()
    {
        resText.text = storedResources.ToString();
    }

    public int Receive(int amount)
    {
        if (amount <= 0)
            return 0;

        storedResources += amount;
        resText.text = storedResources.ToString();
        return amount;
    }
}
