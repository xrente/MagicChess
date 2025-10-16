using UnityEngine;
using System.Collections;

/// <summary>
/// Небольшой Singleton-runner для корутин.
/// Создаёт одиночный GameObject "CoroutineRunner" и не умирает при загрузке сцен.
/// Это гарантирует, что мы можем запускать корутины даже если целевые объекты неактивны.
/// </summary>
public class CoroutineRunner : MonoBehaviour
{
    private static CoroutineRunner _instance;
    public static CoroutineRunner Instance
    {
        get
        {
            if (_instance != null) return _instance;

            var go = new GameObject("[CoroutineRunner]");
            GameObject.DontDestroyOnLoad(go);
            _instance = go.AddComponent<CoroutineRunner>();
            return _instance;
        }
    }

    /// <summary>Запустить корутину на этом runner'е.</summary>
    public Coroutine Run(IEnumerator routine)
    {
        if (routine == null) return null;
        return StartCoroutine(routine);
    }

    /// <summary>Остановить корутину, запущенную на этом runner'е.</summary>
    public void Cancel(Coroutine c)
    {
        if (c == null) return;
        StopCoroutine(c);
    }
}
