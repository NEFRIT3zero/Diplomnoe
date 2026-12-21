using UnityEngine;
using PythonInterpreter;

public class UnityGameApi : MonoBehaviour, IGameAPI
{
    [SerializeField] private TestUnitCore target;

    public double GetX()
    {
        if (target == null)
            throw new System.InvalidOperationException("Тестовый юнит для получения координат не назначен.");

        return target.GetX();
    }

    public double GetY()
    {
        if (target == null)
            throw new System.InvalidOperationException("Тестовый юнит для получения координат не назначен.");

        return target.GetY();
    }

    public void Move(string direction, int distance)
    {
        if (target == null)
        {
            Debug.LogError("Объект для перемещения не назначен.");
            return;
        }

        target.Move(direction, distance);
    }
}