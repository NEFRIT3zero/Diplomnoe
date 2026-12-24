using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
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

    [Serializable]
    private class BuildingReference
    {
        public string id;
        public Building building;
    }

    // Совместимость с текущей тестовой сценой: target доступен как unit1.
    [SerializeField] private TestUnitCore target;
    [SerializeField] private List<UnitReference> units = new List<UnitReference>();
    [SerializeField] private List<BuildingReference> buildings = new List<BuildingReference>();

    private readonly ConcurrentQueue<Action> mainThreadQueue = new ConcurrentQueue<Action>();
    private int mainThreadId;
    private ExecutionController executionController;

    private void Awake()
    {
        mainThreadId = Thread.CurrentThread.ManagedThreadId;
    }

    // Вызывается PythonRunner каждый кадр, пока работает интерпретатор.
    // Все обращения к объектам Unity выполняются из главного потока.
    public void SetExecutionController(ExecutionController controller)
    {
        executionController = controller;
        UpdateUnitExecutionState();
    }

    private void UpdateUnitExecutionState()
    {
        bool paused = executionController != null && executionController.IsPaused;
        bool stopped = executionController != null && executionController.IsStopped;

        if (target != null)
            target.SetExecutionState(paused, stopped);

        for (int i = 0; i < units.Count; i++)
        {
            if (units[i] != null && units[i].unit != null)
                units[i].unit.SetExecutionState(paused, stopped);
        }
    }

    public void ProcessPendingCalls()
    {
        UpdateUnitExecutionState();

        while (mainThreadQueue.TryDequeue(out Action action))
            action();
    }

    public IGameUnit GetUnit(string id)
    {
        TestUnitCore unit = InvokeOnMainThread(() => FindUnit(id));
        return new ThreadSafeGameUnit(this, unit);
    }

    public IGameBuilding GetBuilding(string id)
    {
        Building building = InvokeOnMainThread(() => FindBuilding(id));
        return new ThreadSafeGameBuilding(this, building);
    }

    private TestUnitCore FindUnit(string id)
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

    private Building FindBuilding(string id)
    {
        if (string.IsNullOrWhiteSpace(id))
            throw new ArgumentException("Идентификатор здания не может быть пустым.");

        for (int i = 0; i < buildings.Count; i++)
        {
            BuildingReference entry = buildings[i];
            if (entry != null && entry.id == id)
            {
                if (entry.building == null)
                    throw new InvalidOperationException("Для здания '" + id + "' не назначен объект.");

                return entry.building;
            }
        }

        throw new InvalidOperationException("Здание с идентификатором '" + id + "' не найдено.");
    }

    private T InvokeOnMainThread<T>(Func<T> callback)
    {
        if (Thread.CurrentThread.ManagedThreadId == mainThreadId)
            return callback();

        T result = default(T);
        Exception exception = null;
        using (ManualResetEvent completed = new ManualResetEvent(false))
        {
            mainThreadQueue.Enqueue(() =>
            {
                try { result = callback(); }
                catch (Exception ex) { exception = ex; }
                finally { completed.Set(); }
            });

            completed.WaitOne();
        }

        if (exception != null)
            throw exception;

        return result;
    }

    private void MoveAndWait(TestUnitCore unit, string direction, int distance)
    {
        if (Thread.CurrentThread.ManagedThreadId == mainThreadId)
        {
            unit.Move(direction, distance);
            return;
        }

        Exception movementException = null;
        using (ManualResetEvent completed = new ManualResetEvent(false))
        {
            mainThreadQueue.Enqueue(() =>
            {
                try
                {
                    unit.Move(direction, distance, () => completed.Set());
                }
                catch (Exception ex)
                {
                    movementException = ex;
                    completed.Set();
                }
            });

            completed.WaitOne();
        }

        if (movementException != null)
            throw movementException;
    }

    private sealed class ThreadSafeGameUnit : IGameUnit
    {
        private readonly UnityGameApi owner;
        private readonly TestUnitCore unit;

        public ThreadSafeGameUnit(UnityGameApi owner, TestUnitCore unit)
        {
            this.owner = owner;
            this.unit = unit;
        }

        public void Move(string direction, int distance)
        {
            owner.MoveAndWait(unit, direction, distance);
        }

        public double GetX()
        {
            return owner.InvokeOnMainThread(() => unit.GetX());
        }

        public double GetY()
        {
            return owner.InvokeOnMainThread(() => unit.GetY());
        }

        public int Mine()
        {
            return owner.InvokeOnMainThread(() => unit.Mine());
        }

        public int Unload()
        {
            return owner.InvokeOnMainThread(() => unit.Unload());
        }
    }

    private sealed class ThreadSafeGameBuilding : IGameBuilding
    {
        private readonly UnityGameApi owner;
        private readonly Building building;

        public ThreadSafeGameBuilding(UnityGameApi owner, Building building)
        {
            this.owner = owner;
            this.building = building;
        }

        public List<double> GetCoordinates()
        {
            return owner.InvokeOnMainThread(() => building.GetCoordinates());
        }
    }
}