using System;
using System.Collections.Generic;
using UnityEngine;
using PythonInterpreter;

public class UnityGameApi : MonoBehaviour, IGameAPI
{
    [Serializable]
    private class UnitReference
    {
        public string id;
        public TestUnitCore unit;
    }

    // Совместимость с текущей тестовой сценой: target доступен как unit1.
    [SerializeField] private TestUnitCore target;
    [SerializeField] private List<UnitReference> units = new List<UnitReference>();

    public IGameUnit GetUnit(string id)
    {
        if (string.IsNullOrWhiteSpace(id))
            throw new ArgumentException("Идентификатор юнита не может быть пустым.");

        if (id == "unit1" && target != null)
            return target;

        for (int i = 0; i < units.Count; i++)
        {
            UnitReference entry = units[i];
            if (entry != null && entry.id == id)
            {
                if (entry.unit == null)
                    throw new InvalidOperationException("Для юнита '" + id + "' не назначен объект.");

                return entry.unit;
            }
        }

        throw new InvalidOperationException("Юнит с идентификатором '" + id + "' не найден.");
    }
}
