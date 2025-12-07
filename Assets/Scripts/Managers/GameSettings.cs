using UnityEngine;

public class GameSettings : MonoBehaviour
{
    public static GameSettings Instance { get; private set; }

    [Header("Gameplay toggles")]
    [Tooltip("Если false — способности (skills/ultimates) отключены для игрока и ИИ")]
    public bool enableSkills = true;

    // Можно добавить другие глобальные переключатели сюда

    private void Awake()
    {
        if (Instance != null && Instance != this)
            Destroy(gameObject);
        else
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
    }
}
