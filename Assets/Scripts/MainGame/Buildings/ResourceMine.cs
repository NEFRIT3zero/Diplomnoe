using System;
using TMPro;
using UnityEngine;

public class ResourceMine : Building
{
    [SerializeField] private int remainingResources = 500;
    [SerializeField] private TextMeshPro resText;

    private void Start()
    {
        resText.text = remainingResources.ToString();
    }
    public int Extract(int amount)
    {
        if (amount <= 0 || remainingResources <= 0)
            return 0;

        int extracted = Mathf.Min(amount, remainingResources);
        remainingResources -= extracted;
        resText.text = remainingResources.ToString();
        return extracted;
    }
}
