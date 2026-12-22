using System.Collections.Generic;

namespace PythonInterpreter
{
    public interface IGameBuilding
    {
        List<double> GetCoordinates();
    }

    public interface IGameUnit
    {
        void Move(string direction, int distance);
        double GetX();
        double GetY();
        int Mine();
        int Unload();
    }

    public interface IGameAPI
    {
        IGameUnit GetUnit(string id);
        IGameBuilding GetBuilding(string id);
    }
}
