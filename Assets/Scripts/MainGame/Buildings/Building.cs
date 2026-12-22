using System.Collections.Generic;
using UnityEngine;
using PythonInterpreter;

public abstract class Building : MonoBehaviour, IGameBuilding
{
    public List<double> GetCoordinates()
    {
        return new List<double>
        {
            transform.position.x,
            transform.position.y
        };
    }
}
