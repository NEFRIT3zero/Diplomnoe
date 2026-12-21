using UnityEngine;
using PythonInterpreter;

public class UnityGameApi : MonoBehaviour, IGameAPI
{
    [SerializeField] private TestUnitCore target;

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