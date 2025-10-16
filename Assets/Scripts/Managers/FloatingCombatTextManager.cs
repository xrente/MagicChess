using UnityEngine;
using UnityEngine.UI;

public class FloatingCombatTextManager : MonoBehaviour
{
    public static FloatingCombatTextManager Instance;

    [SerializeField] private GameObject floatingTextPrefab;

    [Header("Позиционирование")]
    [SerializeField] private Vector3 boardCenterOffset = Vector3.zero; // fallback offset

    [Header("Рандомизация появления")]
    [SerializeField] private float maxRandomAngle = 6f;
    [SerializeField] private float maxRandomOffset = 0.2f; // world units

    [Header("Высота появления")]
    [SerializeField] private float damageVerticalOffset = 0.5f;
    [SerializeField] private float healVerticalOffset = 0.5f;
    [SerializeField] private float buffVerticalOffset = 0.5f;

    [Header("Анимации")]
    public AnimationCurve damageScaleCurve;
    public AnimationCurve damageAlphaCurve;
    public AnimationCurve healScaleCurve;
    public AnimationCurve healAlphaCurve;
    public AnimationCurve buffScaleCurve;
    public AnimationCurve buffAlphaCurve;

    private Canvas cachedRootCanvas = null;

    private void Awake()
    {
        Instance = this;
        cachedRootCanvas = FindRootCanvas();
    }

    // ------------------------
    // Public API — Vector3 overloads (backwards compatible)
    // ------------------------
    public void ShowDamage(Vector3 worldPos, int amount, AttackType type = AttackType.Physical)
    {
        Color color = ColorForType(type);
        Vector3 spawnPos = worldPos + boardCenterOffset + Vector3.up * damageVerticalOffset;
        SpawnText(spawnPos, $"-{amount}", color, null, damageScaleCurve, damageAlphaCurve);
    }

    public void ShowHeal(Vector3 worldPos, int amount)
    {
        Vector3 spawnPos = worldPos + boardCenterOffset + Vector3.up * healVerticalOffset;
        SpawnText(spawnPos, $"+{amount}", Color.green, null, healScaleCurve, healAlphaCurve);
    }

    public void ShowBuff(Vector3 worldPos, string buffName, bool isPositive, Sprite icon = null)
    {
        Color color = isPositive ? Color.cyan : Color.magenta;
        Vector3 spawnPos = worldPos + boardCenterOffset + Vector3.up * buffVerticalOffset;
        SpawnText(spawnPos, buffName, color, icon, buffScaleCurve, buffAlphaCurve);
    }

    // ------------------------
    // Public API — PieceComponent overloads (preferred)
    // ------------------------
    public void ShowDamage(PieceComponent piece, int amount, AttackType type = AttackType.Physical)
    {
        Vector3 center = GetPieceCenter(piece);
        Vector3 spawnPos = center + Vector3.up * damageVerticalOffset;
        Color color = ColorForType(type);
        SpawnText(spawnPos, $"-{amount}", color, null, damageScaleCurve, damageAlphaCurve);
    }

    public void ShowHeal(PieceComponent piece, int amount)
    {
        Vector3 center = GetPieceCenter(piece);
        Vector3 spawnPos = center + Vector3.up * healVerticalOffset;
        SpawnText(spawnPos, $"+{amount}", Color.green, null, healScaleCurve, healAlphaCurve);
    }

    public void ShowBuff(PieceComponent piece, string buffName, bool isPositive, Sprite icon = null)
    {
        Color color = isPositive ? Color.cyan : Color.magenta;
        Vector3 center = GetPieceCenter(piece);
        Vector3 spawnPos = center + Vector3.up * buffVerticalOffset;
        SpawnText(spawnPos, buffName, color, icon, buffScaleCurve, buffAlphaCurve);
    }

    // ------------------------
    // Helpers
    // ------------------------
    private Color ColorForType(AttackType type)
    {
        return type switch
        {
            AttackType.Physical => Color.red,
            AttackType.Magical => Color.blue,
            AttackType.Pure => Color.yellow,
            _ => Color.red
        };
    }

    /// <summary>
    /// Получает центр для спавна попапа. Сначала пытаемся взять уже вычисленные индексы boardPosition у PieceComponent
    /// и через BoardManager.BoardToWorld получить центр клетки. Если это недоступно/вне диапазона — fallback на renderer.center
    /// или transform.position.
    /// </summary>
    private Vector3 GetPieceCenter(PieceComponent piece)
    {
        if (piece == null) return Vector3.zero;

        // Сначала — попытка взять уже сохранённый boardPosition (устанавливается в SpawnAndPlacePiece через SetPosition)
        if (BoardManager.Instance != null)
        {
            Vector2Int bp = piece.boardPosition;
            if (bp.x >= 0 && bp.x < BoardManager.Instance.boardSize && bp.y >= 0 && bp.y < BoardManager.Instance.boardSize)
            {
                // Возвращаем центр клетки (y = 0; внешний vertical offset будет добавлен при вызове ShowDamage/ShowHeal)
                return BoardManager.Instance.BoardToWorld(bp.x, bp.y, 0f);
            }
        }

        // Если boardPosition отсутствует/вне диапазона — пытаться взять renderer.bounds.center
        Renderer r = piece.GetComponentInChildren<Renderer>();
        if (r != null)
            return r.bounds.center;

        // Финальный fallback — позиция трансформа (+ небольшой оффсет, если нужен)
        return piece.transform.position + boardCenterOffset;
    }

    private Canvas FindRootCanvas()
    {
        Canvas[] canvases = Object.FindObjectsByType<Canvas>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None
        );
        if (canvases == null || canvases.Length == 0) return null;

        // Prefer Overlay -> ScreenSpaceCamera -> WorldSpace
        foreach (var c in canvases) if (c.renderMode == RenderMode.ScreenSpaceOverlay) return c;
        foreach (var c in canvases) if (c.renderMode == RenderMode.ScreenSpaceCamera) return c;
        return canvases[0];
    }

    /// <summary>
    /// Универсальный спаун: корректно ставит UI (RectTransform на ScreenSpace Canvas)
    /// и world объекты (3D). Правильно корретирует world->canvas конвертацию в зависимости от renderMode.
    /// </summary>
    private void SpawnText(Vector3 worldPos, string text, Color color, Sprite icon,
                       AnimationCurve scaleCurve, AnimationCurve alphaCurve)
    {
        Debug.Log($"[FCT.Spawn] Enter SpawnText: worldPos={worldPos}, text=\"{text}\", prefab={(floatingTextPrefab ? floatingTextPrefab.name : "NULL")}");

        if (floatingTextPrefab == null)
        {
            Debug.LogWarning("FloatingCombatTextManager: floatingTextPrefab not assigned!");
            return;
        }

        // random offsets (world units)
        float randomAngle = Random.Range(-maxRandomAngle, maxRandomAngle);
        float rx = Random.Range(-maxRandomOffset, maxRandomOffset);
        float rz = Random.Range(-maxRandomOffset, maxRandomOffset);
        Vector3 worldRandomOffset = new Vector3(rx, 0f, rz);
        Debug.Log($"[FCT.Spawn] randomAngle={randomAngle}, worldRandomOffset={worldRandomOffset}");

        bool prefabIsUI = floatingTextPrefab.GetComponent<RectTransform>() != null;
        Debug.Log($"[FCT.Spawn] prefabIsUI={prefabIsUI}");

        if (prefabIsUI)
        {
            // --- UI branch: позиционируем элемент в rootCanvas ---
            Canvas rootCanvas = FindRootCanvas();
            if (rootCanvas == null)
            {
                Debug.LogWarning("[FCT] No Canvas found, fallback to world object.");
                GameObject goFallback = Instantiate(floatingTextPrefab, worldPos + worldRandomOffset, Quaternion.identity);
                var fctFallback = goFallback.GetComponent<FloatingCombatText>();
                fctFallback?.Init(text, color, icon, randomAngle, worldRandomOffset, scaleCurve, alphaCurve, worldPos + worldRandomOffset, null, Camera.main);
                Debug.Log($"[FCT.Spawn] Fallback instantiated in world at {worldPos + worldRandomOffset}");
                return;
            }

            RectTransform canvasRect = rootCanvas.GetComponent<RectTransform>();
            Debug.Log($"[FCT.Spawn] Found rootCanvas='{rootCanvas.name}', renderMode={rootCanvas.renderMode}, canvasRect.size={canvasRect.rect.size}");

            // Выбор камер: одна для WorldToScreenPoint, другая (или null) для ScreenPointToLocalPointInRectangle / ScreenPointToWorldPointInRectangle
            Camera cameraForWorldToScreen = (rootCanvas.renderMode == RenderMode.ScreenSpaceCamera) ? rootCanvas.worldCamera : Camera.main;
            Camera cameraForScreenToRect = (rootCanvas.renderMode == RenderMode.ScreenSpaceCamera) ? rootCanvas.worldCamera : null;
            Debug.Log($"[FCT.Spawn] cameraForWorldToScreen={(cameraForWorldToScreen ? cameraForWorldToScreen.name : "null")}, cameraForScreenToRect={(cameraForScreenToRect ? cameraForScreenToRect.name : "null")}");

            // Конвертация world->screen
            Vector2 screenBase = RectTransformUtility.WorldToScreenPoint(cameraForWorldToScreen, worldPos);
            Vector2 screenRand = RectTransformUtility.WorldToScreenPoint(cameraForWorldToScreen, worldPos + worldRandomOffset);
            Debug.Log($"[FCT.Spawn] screenBase={screenBase}, screenRand={screenRand}");

            // Конвертация screen->local (для проверки/резерва)
            Vector2 localBase;
            bool okBase = RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screenBase, cameraForScreenToRect, out localBase);
            Vector2 localRand;
            bool okRand = RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screenRand, cameraForScreenToRect, out localRand);
            Debug.Log($"[FCT.Spawn] ScreenPointToLocalPointInRectangle: okBase={okBase}, localBase={localBase}; okRand={okRand}, localRand={localRand}");

            // Инстанцируем в Canvas
            GameObject goUI = Instantiate(floatingTextPrefab, rootCanvas.transform, false);
            RectTransform rt = goUI.GetComponent<RectTransform>();
            if (rt != null)
            {
                rt.SetParent(rootCanvas.transform, false);
                rt.localScale = Vector3.one;
                rt.localRotation = Quaternion.identity;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);

                // Надёжное позиционирование: используем локальную позицию (anchoredPosition),
                // вычисленную ранее через ScreenPointToLocalPointInRectangle.
                // Если конверсия не удалась, используем нулевой оффсет (и логируем предупреждение).
                if (okRand)
                {
                    rt.anchoredPosition = localRand;
                }
                else if (okBase)
                {
                    Debug.LogWarning("[FCT.Spawn] localRand conversion failed, using localBase as fallback.");
                    rt.anchoredPosition = localBase;
                }
                else
                {
                    Debug.LogWarning("[FCT.Spawn] Both local conversions failed — setting anchoredPosition = Vector2.zero as last resort.");
                    rt.anchoredPosition = Vector2.zero;
                }

                // чтобы элемент был поверх всех
                rt.SetAsLastSibling();

                Debug.Log($"[FCT.Spawn] Instantiated UI prefab. rt.anchoredPosition={rt.anchoredPosition}, rt.sizeDelta={rt.sizeDelta}");
            }
            else
            {
                Debug.LogError("[FCT.Spawn] Instantiated prefab has no RectTransform! It should be a UI prefab with RectTransform on root.");
            }

            // --- После GameObject goUI = Instantiate(floatingTextPrefab, rootCanvas.transform, false);
            //RectTransform rt = goUI.GetComponent<RectTransform>();

            // DIAGNOSTICS: распечатать цепочку родителей
            Transform t = goUI.transform;
            string chain = t.name;
            Transform cur = t.parent;
            while (cur != null)
            {
                chain = cur.name + " / " + chain;
                cur = cur.parent;
            }
            Debug.Log("[FCT.Debug] Parent chain: " + chain);

            // DIAGNOSTICS: rect info
            if (rt != null)
            {
                Debug.Log($"[FCT.Debug] rt.name={rt.name}, anchoredPosition={rt.anchoredPosition}, localPosition={rt.localPosition}, position={rt.position}, sizeDelta={rt.sizeDelta}, pivot={rt.pivot}, anchorMin={rt.anchorMin}, anchorMax={rt.anchorMax}, localScale={rt.localScale}");

                // world corners — полезно понять, где реально находятся углы UI в мировых координатах
                Vector3[] corners = new Vector3[4];
                rt.GetWorldCorners(corners);
                Debug.Log($"[FCT.Debug] WorldCorners: TL={corners[1]}, TR={corners[2]}, BR={corners[3]}, BL={corners[0]}");

                // Просканируем родителей на наличие не-нулевых RectTransform offsets / weird anchors
                Transform p = rt.parent;
                while (p != null)
                {
                    var prt = p as RectTransform;
                    if (prt != null)
                    {
                        Debug.Log($"[FCT.Debug] Parent '{p.name}': anchored={prt.anchoredPosition}, localPos={prt.localPosition}, pivot={prt.pivot}, anchors=({prt.anchorMin},{prt.anchorMax}), size={prt.rect.size}, scale={prt.localScale}");
                    }
                    p = p.parent;
                }

                // Canvas info
                Canvas c = rootCanvas;
                var scaler = c.GetComponent<UnityEngine.UI.CanvasScaler>();
                Debug.Log($"[FCT.Debug] Canvas='{c.name}' renderMode={c.renderMode}, worldCamera={(c.worldCamera ? c.worldCamera.name : "null")}, rectSize={canvasRect.rect.size}, pivot={canvasRect.pivot}, hasCanvasScaler={(scaler != null)}");
                if (scaler != null)
                {
                    Debug.Log($"[FCT.Debug] CanvasScaler: uiScaleMode={scaler.uiScaleMode}, referenceResolution={scaler.referenceResolution}, match={scaler.matchWidthOrHeight}");
                }
            }
            else
            {
                Debug.LogWarning("[FCT.Debug] Instantiated prefab has NO RectTransform on root!");
            }

            // Передаём компоненту нужные ссылки (если Init ожидает Canvas/camera)
            var uiFct = goUI.GetComponent<FloatingCombatText>();
            if (uiFct != null)
            {
                uiFct.Init(text, color, icon, randomAngle, worldRandomOffset, scaleCurve, alphaCurve, worldPos + worldRandomOffset, rootCanvas, cameraForScreenToRect);
                Debug.Log("[FCT.Spawn] Called uiFct.Init(...)");
            }
            else
            {
                Debug.LogWarning("[FCT.Spawn] Instantiated UI prefab does not contain FloatingCombatText component.");
            }
        }
        else
        {
            // Non-UI prefab: instantiate at world position (with offset)
            GameObject go = Instantiate(floatingTextPrefab, worldPos + worldRandomOffset, Quaternion.identity);
            var fct = go.GetComponent<FloatingCombatText>();
            if (fct != null)
            {
                fct.Init(text, color, icon, randomAngle, Vector3.zero, scaleCurve, alphaCurve, worldPos + worldRandomOffset);
                Debug.Log($"[FCT.Spawn] Instantiated non-UI prefab at {worldPos + worldRandomOffset}");
            }
            else
            {
                Debug.LogWarning("[FCT.Spawn] Instantiated non-UI prefab does not contain FloatingCombatText component.");
            }
            return;
        }
    }
}
