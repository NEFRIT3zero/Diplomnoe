using UnityEngine;

public interface IGameAPI
{
    double GetX();
    double GetY();
    void Move(string direction, int distance);
}
