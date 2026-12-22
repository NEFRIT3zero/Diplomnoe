using UnityEngine;

public class ResourceMine : Building
{
    [SerializeField] private int remainingResources = 500;

    public int Extract(int amount)
    {
        if (amount <= 0 || remainingResources <= 0)
            return 0;

        int extracted = Mathf.Min(amount, remainingResources);
        remainingResources -= extracted;
        return extracted;
    }
}
