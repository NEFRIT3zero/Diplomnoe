using System;
using System.Collections;
using UnityEngine;
using PythonInterpreter;

public class TestUnitCore : MonoBehaviour, IGameUnit
{
    [SerializeField] private float moveSpeed = 2f;
    private void Start()
    {
        Move("right", 10);
    }



    public double GetX()
    {
        return transform.position.x;
    }

    public double GetY()
    {
        return transform.position.y;
    }

    public void Move(string direction, int distance)
    {
        Vector2 target = transform.position;

        switch (direction.ToLower())
        {
            case "up": target += Vector2.up * distance; break;
            case "down": target += Vector2.down * distance; break;
            case "left": target += Vector2.left * distance; break;
            case "right": target += Vector2.right * distance; break;
            default: Debug.LogError("Unknown direction: " + direction); return;
        }

        StartCoroutine(MoveCorutine(target));

    }

    private IEnumerator MoveCorutine(Vector2 target)
    {
        while (Vector3.Distance(transform.position, target) > 0.01f)
        {
            transform.position = Vector2.MoveTowards(transform.position, target, moveSpeed);
            yield return null;
        }

        transform.position = target;
    }

}
