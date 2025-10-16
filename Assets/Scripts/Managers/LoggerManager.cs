using UnityEngine;
using System.Collections.Generic;

public class LoggerManager : MonoBehaviour
{
    public static LoggerManager Instance;

    private List<string> log = new List<string>();

    void Awake()
    {
        Instance = this;
    }

    public void LogAttack(string message)
    {
        log.Add(message);
        Debug.Log(message); // для отладки в консоли
    }

    public List<string> GetLog()
    {
        return log;
    }

    public void ClearLog()
    {
        log.Clear();
    }
}