using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Категория поп-апа — используется менеджером и самими префабами.
/// </summary>
public enum FloatingTextCategory
{
    Damage,
    Heal,
    Buff
}

public class FloatingCombatTextManager2 : MonoBehaviour
{
    public static FloatingCombatTextManager2 Instance;

    [Header("Refs")]
    [Tooltip("Root canvas used for all floating texts")]
    [SerializeField] private Canvas rootCanvas;

    [Tooltip("Prefab for floating text. Must have FloatingCombatText2 component, RectTransform, CanvasGroup and a TextMeshProUGUI inside.")]
    [SerializeField] private GameObject floatingTextPrefab;

    [Header("Pooling")]
    [SerializeField] private int initialPoolSize = 20;
    [SerializeField] private int maxPoolSize = 200;

    [Header("Default visual")]
    [SerializeField] private float defaultWorldVerticalOffset = 0.5f; // vertical offset in world units above bounds.center
    [SerializeField] private float defaultLifetime = 1.0f; // seconds
    [SerializeField] private float defaultScreenRise = 60f; // pixels to rise in canvas space

    private RectTransform _canvasRect;
    private List<FloatingCombatText2> pool = new List<FloatingCombatText2>();

    private void Awake()
    {
        if (Instance != null && Instance != this) Destroy(this);
        Instance = this;

        if (rootCanvas == null)
        {
            var c = FindFirstObjectByType<Canvas>();
            if (c != null) rootCanvas = c;
        }

        if (rootCanvas == null) Debug.LogError("FloatingCombatTextManager2: rootCanvas not set and none found in scene.");

        _canvasRect = rootCanvas ? rootCanvas.transform as RectTransform : null;

        // warm pool
        for (int i = 0; i < initialPoolSize; i++)
        {
            pool.Add(CreateNewInstance());
        }
    }

    private FloatingCombatText2 CreateNewInstance()
    {
        if (floatingTextPrefab == null) throw new System.Exception("floatingTextPrefab is not assigned on FloatingCombatTextManager2");

        var go = Instantiate(floatingTextPrefab, rootCanvas.transform, false);
        go.SetActive(false);
        var comp = go.GetComponent<FloatingCombatText2>();
        if (comp == null)
        {
            Debug.LogError("floatingTextPrefab must contain FloatingCombatText2 component on root.");
            comp = go.AddComponent<FloatingCombatText2>();
        }
        comp.Manager = this;
        return comp;
    }

    private FloatingCombatText2 GetFromPool()
    {
        for (int i = 0; i < pool.Count; i++)
        {
            if (!pool[i].gameObject.activeSelf)
            {
                return pool[i];
            }
        }

        if (pool.Count < maxPoolSize)
        {
            var created = CreateNewInstance();
            pool.Add(created);
            return created;
        }

        // fallback: reuse oldest active (should be rare)
        return pool[0];
    }

    internal void ReturnToPool(FloatingCombatText2 item)
    {
        item.gameObject.SetActive(false);
        // keep item parented under canvas for cleanliness
    }

    public Vector3 GetWorldCenter(Transform t)
    {
        // prefer Renderer bounds center (works with skinned/meshes)
        var rend = t.GetComponentInChildren<Renderer>();
        if (rend != null)
        {
            return rend.bounds.center;
        }

        // fallback to collider
        var col = t.GetComponentInChildren<Collider>();
        if (col != null)
        {
            return col.bounds.center;
        }

        // final fallback
        return t.position;
    }

    // возвращает локальную позицию в RectTransform канваса по world-позиции
    public bool WorldToCanvasLocalPoint(Vector3 worldPosition, out Vector2 localPoint)
    {
        localPoint = Vector2.zero;
        if (rootCanvas == null || _canvasRect == null) return false;

        Camera cam = Camera.main ?? Camera.current;
        if (cam == null) return false;

        Vector3 screenPoint = cam.WorldToScreenPoint(worldPosition);
        if (screenPoint.z <= 0f) return false;

        Camera canvasCam = rootCanvas.renderMode == RenderMode.ScreenSpaceCamera ? rootCanvas.worldCamera : null;
        return RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRect, screenPoint, canvasCam, out localPoint);
    }

    // --- Core generic show helpers (world position) ---
    /// <summary>
    /// Show a floating text at a world position (explicit).
    /// category controls which curves/behaviour the FloatingCombatText2 will use.
    /// </summary>
    public void ShowAtWorldPosition(Vector3 worldPosition, string text, Color color,
    float lifetime = -1f, float screenRise = -1f, Sprite optionalIcon = null,
    FloatingTextCategory category = FloatingTextCategory.Damage,
    Transform followTarget = null, float followVerticalOffset = float.NaN)
    {
        if (rootCanvas == null || _canvasRect == null) return;

        // Если передали followTarget — используем его позицию (центр + вертикальный оффсет) для старта
        Vector3 posToUse = worldPosition;
        if (followTarget != null)
        {
            float vOffset = float.IsNaN(followVerticalOffset) ? defaultWorldVerticalOffset : followVerticalOffset;
            posToUse = GetWorldCenter(followTarget) + Vector3.up * vOffset;
        }

        Vector2 localPoint;
        if (!WorldToCanvasLocalPoint(posToUse, out localPoint)) return;

        var fct = GetFromPool();
        fct.gameObject.SetActive(true);
        var rt = fct.GetComponent<RectTransform>();
        rt.SetParent(rootCanvas.transform, false);
        rt.localScale = Vector3.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);

        float life = lifetime > 0f ? lifetime : defaultLifetime;
        float rise = screenRise > 0f ? screenRise : defaultScreenRise;
        // ПЕРЕДАЁМ followTarget дальше в префаб
        fct.Setup(localPoint, text, color, life, rise, optionalIcon, category, followTarget, followVerticalOffset);
    }

    /// <summary>
    /// Show a floating text above a transform (uses renderer.bounds.center when possible).
    /// </summary>
    public void ShowAboveTransform(Transform target, string text, Color color, float worldVerticalOffset = float.NaN, float lifetime = float.NaN, float screenRise = float.NaN, Sprite optionalIcon = null, FloatingTextCategory category = FloatingTextCategory.Damage)
    {
        if (target == null) return;
        Vector3 worldCenter = GetWorldCenter(target);
        float vOffset = float.IsNaN(worldVerticalOffset) ? defaultWorldVerticalOffset : worldVerticalOffset;
        Vector3 spawnWorld = worldCenter + Vector3.up * vOffset;
        ShowAtWorldPosition(spawnWorld, text, color, float.IsNaN(lifetime) ? defaultLifetime : lifetime, float.IsNaN(screenRise) ? defaultScreenRise : screenRise, optionalIcon, category);
    }

    // --- High-level API matching your calls (these map to categories) ---
    /// <summary>
    /// Показывает урон (цвет зависит от AttackType)
    /// </summary>
    public void ShowDamage(Vector3 worldPos, int amount, AttackType type)
    {
        // color mapping
        Color col = GetColorForAttackType(type);
        ShowAtWorldPosition(worldPos, $"-{amount}", col, defaultLifetime, defaultScreenRise, null, FloatingTextCategory.Damage);
    }

    /// <summary>
    /// Показывает хил (обычно зелёный)
    /// </summary>
    public void ShowHeal(Vector3 worldPos, int amount)
    {
        Color col = Color.green;
        // heal slightly longer by default
        ShowAtWorldPosition(worldPos, $"+{amount}", col, defaultLifetime * 1.2f, defaultScreenRise * 0.9f, null, FloatingTextCategory.Heal);
    }

    /// <summary>
    /// Показывает бафф (имя + опциональная иконка). isPositive влияет на цвет.
    /// </summary>
    public void ShowBuff(Vector3 worldPos, string buffName, bool isPositive, Sprite icon = null)
    {
        // Если камера есть и она движется — отложим показ
        var camCtrl = FindFirstObjectByType<CameraController>();
        if (camCtrl != null && camCtrl.IsCameraMoving())
        {
            // Запускаем корутину ожидания и затем показа.
            // Каждый вызов получает собственный отложенный показ (можно изменить на очередь при желании).
            StartCoroutine(DelayedShowBuffRoutine(worldPos, buffName, isPositive, icon));
            return;
        }

        // Если камера не движется — показываем сразу (как было)
        Color col = isPositive ? new Color(0.2f, 0.85f, 0.4f) : new Color(0.9f, 0.5f, 0.2f);
        ShowAtWorldPosition(worldPos, buffName, col, defaultLifetime, defaultScreenRise * 0.6f, icon, FloatingTextCategory.Buff);
    }

    private Color GetColorForAttackType(AttackType type)
    {
        // Пример маппинга — настройте по проекту
        switch (type)
        {
            case AttackType.Physical:
                return new Color(0.9f, 0.2f, 0.2f); // red-ish
            case AttackType.Magical:
                return new Color(0.25f, 0.45f, 0.95f); // blue-ish
            case AttackType.Pure:
                return new Color(1f, 0.6f, 0f); // orange
            default:
                return Color.white;
        }
    }

    // --- Convenience overloads (if you prefer passing Transform target) ---
    public void ShowDamage(Transform target, int amount, AttackType type)
    {
        if (target == null) return;
        // передаём followTarget — чтобы текст следовал за целью во время поворота камеры
        ShowAtWorldPosition(GetWorldCenter(target) + Vector3.up * defaultWorldVerticalOffset,
            $"-{amount}", GetColorForAttackType(type),
            defaultLifetime, defaultScreenRise, null, FloatingTextCategory.Damage, target, defaultWorldVerticalOffset);
    }

    public void ShowHeal(Transform target, int amount)
    {
        if (target == null) return;
        ShowAtWorldPosition(GetWorldCenter(target) + Vector3.up * defaultWorldVerticalOffset,
            $"+{amount}", Color.green,
            defaultLifetime * 1.2f, defaultScreenRise * 0.9f, null, FloatingTextCategory.Heal, target, defaultWorldVerticalOffset);
    }

    public void ShowBuff(Transform target, string buffName, bool isPositive, Sprite icon = null)
    {
        if (target == null) return;
        Color col = isPositive ? new Color(0.2f, 0.85f, 0.4f) : new Color(0.9f, 0.5f, 0.2f);
        ShowAtWorldPosition(GetWorldCenter(target) + Vector3.up * defaultWorldVerticalOffset,
            buffName, col,
            defaultLifetime, defaultScreenRise * 0.6f, icon, FloatingTextCategory.Buff, target, defaultWorldVerticalOffset);
    }

    // Корутину можно поместить в тот же класс (FloatingCombatTextManager2)
    private IEnumerator DelayedShowBuffRoutine(Vector3 worldPos, string buffName, bool isPositive, Sprite icon)
    {
        var camCtrl = FindFirstObjectByType<CameraController>();
        // Safety: если нет контроллера — просто покажем сразу
        if (camCtrl == null)
        {
            ShowBuff(worldPos, buffName, isPositive, icon);
            yield break;
        }

        // Ждём, пока камера не перестанет двигаться
        while (camCtrl.IsCameraMoving())
            yield return null;

        // Небольшая дополнительная задержка, чтобы камера уже полностью установилась (настраиваемая)
        yield return new WaitForSeconds(0.02f);

        // Показываем
        Color col = isPositive ? new Color(0.2f, 0.85f, 0.4f) : new Color(0.9f, 0.5f, 0.2f);
        ShowAtWorldPosition(worldPos, buffName, col, defaultLifetime, defaultScreenRise * 0.6f, icon, FloatingTextCategory.Buff);
    }
}
