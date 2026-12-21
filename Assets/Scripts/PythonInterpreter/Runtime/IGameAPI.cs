namespace PythonInterpreter
{
    public interface IGameUnit
    {
        void Move(string direction, int distance);
        double GetX();
        double GetY();
    }

    public interface IGameAPI
    {
        IGameUnit GetUnit(string id);
    }
}
