using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class PieceDetailsPanel : MonoBehaviour
{
    [Header("Header")]
    public Image iconImage;
    public TextMeshProUGUI nameText;
    public TextMeshProUGUI typeText;

    [Header("Stats")]
    public TextMeshProUGUI hpText;
    public TextMeshProUGUI dmgText;
    public TextMeshProUGUI physResText;
    public TextMeshProUGUI magResText;
    public TextMeshProUGUI manaText;
    public TextMeshProUGUI moveCostText;
    public TextMeshProUGUI attackCostText;

    [Header("Available Skills (list)")]
    public RectTransform availableSkillsContent; // content for general available list (optional)
    public SkillButton skillButtonPrefab;

    [Header("Assigned Skill Slots (SkillSection)")]
    public RectTransform assignedSkillsContainer;       // container for active skill slots (3)
    public RectTransform assignedUltimateContainer;     // container for ultimate slot (1)
    public AssignedSkillSlot assignedSkillSlotPrefab;
    public int assignedActiveSlotsCount = 3;

    [Header("Skill Selector Popup")]
    public SkillSelectorPanel skillSelectorPanelPrefab; // prefab (disabled by default)
    private SkillSelectorPanel skillSelectorInstance;

    [Header("Animations")]
    public CanvasGroup canvasGroup;
    public float slideDuration = 0.18f;
    public Vector2 hiddenAnchoredPos = new Vector2(400, 0);
    public Vector2 shownAnchoredPos = Vector2.zero;

    // События - старые (для совместимости)
    public Action<SkillSO> OnRequestAssignSkill;    // legacy: просто SkillSO
    public Action<int> OnRequestRemoveAssignedSlot; // legacy: только индекс (без info)

    // Новые события с дополнительной информацией (slotIndex, isUltimate)
    public Action<int, bool, SkillSO> OnRequestAssignSkillToSlot;
    public Action<int, bool> OnRequestRemoveAssignedSlotWithFlag;

    private PieceDataSO currentPiece;
    private RectTransform rt;
    private List<SkillButton> spawnedSkillButtons = new List<SkillButton>();
    private List<AssignedSkillSlot> spawnedAssignedSlots = new List<AssignedSkillSlot>();
    private AssignedSkillSlot spawnedUltimateSlot;
    private Coroutine currentRoutine = null;
    // Какая сторона сейчас редактируется в этой панели (true = white, false = black)
    private bool panelIsWhite = true;

    // runtime-assigned lists (local UI state)
    private List<SkillSO> runtimeAssignedActive = new List<SkillSO>();
    private SkillSO runtimeAssignedUltimate = null;

    private void Awake()
    {
        rt = GetComponent<RectTransform>();
        if (canvasGroup == null) canvasGroup = GetComponent<CanvasGroup>();

        BuildAssignedSlots();
        HideInstant();
    }

    /// <summary>
    /// Сообщает панели, какую сторону (white/black) показывать/редактировать.
    /// DeckPanelManager вызывает этот метод при переключении вкладки.
    /// </summary>
    public void SetSide(bool isWhite)
    {
        panelIsWhite = isWhite;
    }

    /// <summary>
    /// Принудительно обновляет отображение назначенных скиллов/ульт для текущего piece (если он открыт),
    /// беря данные из DeckManager с учётом panelIsWhite (side). Вызывается при переключении вкладки (white/black).
    /// </summary>
    public void RefreshForCurrentSide()
    {
        // Если панель сейчас не показывает никакую фигуру — ничего не делаем
        if (currentPiece == null) return;

        // Получаем DeckManager
        var dm = DeckManager.Instance;
        if (dm == null)
        {
            // Если DeckManager нет — просто вернёмся (ничего не обновляем)
            return;
        }

        // Попробуем получить назначенные скиллы для текущей фигуры (по pieceType и panelIsWhite)
        // Предполагается, что DeckManager имеет метод: GetAssignedSkillsFor(PieceType, bool)
        var assigned = dm.GetAssignedSkillsFor(currentPiece.pieceType, panelIsWhite);

        // Если assigned == null, то считаем, что для этой стороны явных назначений нет:
        // очистим runtimeAssignedActive и визуальные слоты
        if (assigned == null)
        {
            for (int i = 0; i < runtimeAssignedActive.Count && i < spawnedAssignedSlots.Count; i++)
            {
                runtimeAssignedActive[i] = null;
                spawnedAssignedSlots[i].SetEmpty();
            }
        }
        else
        {
            // Заполним runtimeAssignedActive и визуальные представления
            for (int i = 0; i < assignedActiveSlotsCount; i++)
            {
                SkillSO s = (i < assigned.Count) ? assigned[i] : null;

                if (i < runtimeAssignedActive.Count) runtimeAssignedActive[i] = s;
                if (i < spawnedAssignedSlots.Count)
                {
                    if (s != null) spawnedAssignedSlots[i].SetSkill(s);
                    else spawnedAssignedSlots[i].SetEmpty();
                }
            }
        }

        // Ультимейт: берём через DeckManager.GetAssignedUltimateFor (если у тебя такой метод)
        SkillSO assignedUlt = null;
        try
        {
            assignedUlt = dm.GetAssignedUltimateFor(currentPiece.pieceType, panelIsWhite);
        }
        catch
        {
            assignedUlt = null;
        }

        runtimeAssignedUltimate = assignedUlt;
        if (spawnedUltimateSlot != null)
        {
            if (assignedUlt != null) spawnedUltimateSlot.SetSkill(assignedUlt);
            else spawnedUltimateSlot.SetEmpty();
        }

        // И (опционально) обновим остальную UI-информацию (название / иконка)
        UpdateVisuals(); // если у тебя есть метод, который обновляет nameText/hpText/ikon и т.д.
    }

    void BuildAssignedSlots()
    {
        // cleanup active
        if (assignedSkillsContainer != null)
        {
            foreach (Transform t in assignedSkillsContainer) Destroy(t.gameObject);
        }
        spawnedAssignedSlots.Clear();
        runtimeAssignedActive.Clear();

        // create active slots
        for (int i = 0; i < assignedActiveSlotsCount; i++)
        {
            var s = Instantiate(assignedSkillSlotPrefab, assignedSkillsContainer);
            int idx = i;
            s.Init(idx, false);
            s.OnSlotClicked += (slotIdx, isUlt) => OpenSkillSelector(slotIdx, isUlt);
            s.OnRemoveRequested += (slotIdx) => HandleAssignedRemove(slotIdx, false);
            spawnedAssignedSlots.Add(s);
            runtimeAssignedActive.Add(null);
        }

        // cleanup ultimate
        if (assignedUltimateContainer != null)
        {
            foreach (Transform t in assignedUltimateContainer) Destroy(t.gameObject);
        }
        spawnedUltimateSlot = null;
        runtimeAssignedUltimate = null;

        // create ultimate slot
        if (assignedUltimateContainer != null && assignedSkillSlotPrefab != null)
        {
            var u = Instantiate(assignedSkillSlotPrefab, assignedUltimateContainer);
            u.Init(0, true); // index 0 for ultimate in its own container
            u.OnSlotClicked += (slotIdx, isUlt) => OpenSkillSelector(slotIdx, isUlt);
            u.OnRemoveRequested += (slotIdx) => HandleAssignedRemove(slotIdx, true);
            spawnedUltimateSlot = u;
        }
    }

    private void HandleAssignedRemove(int slotIndex, bool isUltimate)
    {
        // Clear UI / runtime state for конкретного слота
        if (!isUltimate)
        {
            if (slotIndex >= 0 && slotIndex < runtimeAssignedActive.Count)
            {
                runtimeAssignedActive[slotIndex] = null;
                spawnedAssignedSlots[slotIndex].SetEmpty();
            }
        }
        else
        {
            runtimeAssignedUltimate = null;
            if (spawnedUltimateSlot != null) spawnedUltimateSlot.SetEmpty();
        }

        // НЕ вызываем legacy OnRequestRemoveAssignedSlot (оно могло вызывать глобальные удаления по значению).
        // Вызываем только современное событие с явной информацией о слоте.
        OnRequestRemoveAssignedSlotWithFlag?.Invoke(slotIndex, isUltimate);

        // Если у вас есть внешняя логика, которая слушает только старое событие — 
        // замените её на подписку на OnRequestRemoveAssignedSlotWithFlag,
        // чтобы получать точный индекс и флаг isUltimate.
    }

    #region Show/Hide animations
    public void ShowFor(PieceDataSO piece)
    {
        if (piece == null)
        {
            Hide();
            return;
        }

        currentPiece = piece;

        runtimeAssignedActive.Clear();
        runtimeAssignedActive.Capacity = assignedActiveSlotsCount;
        for (int i = 0; i < assignedActiveSlotsCount; i++) runtimeAssignedActive.Add(null);
        runtimeAssignedUltimate = null;

        UpdateVisuals();

        // Ensure references
        if (rt == null) rt = GetComponent<RectTransform>();
        if (canvasGroup == null) canvasGroup = GetComponent<CanvasGroup>();

        // Если объект неактивен — активируем его ПЕРЕД запуском корутины
        if (!gameObject.activeSelf)
            gameObject.SetActive(true);

        // Подготовим начальное состояние для анимации
        if (rt != null) rt.anchoredPosition = hiddenAnchoredPos;
        if (canvasGroup != null)
        {
            canvasGroup.alpha = 0f;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;
        }

        // Отменяем предыдущую анимацию, если была
        if (currentRoutine != null)
        {
            CoroutineRunner.Instance.Cancel(currentRoutine);
            currentRoutine = null;
        }

        // Запускаем анимацию на безопасном runner'e
        currentRoutine = CoroutineRunner.Instance.Run(AnimateIn());
    }

    public void Hide()
    {
        // Если объект уже неактивен — просто применяем мгновенное скрытие и выходим.
        if (!gameObject.activeSelf)
        {
            HideInstant();
            return;
        }

        // Отменяем текущую анимацию (если есть)
        if (currentRoutine != null)
        {
            CoroutineRunner.Instance.Cancel(currentRoutine);
            currentRoutine = null;
        }

        // Запускаем анимацию скрытия на runner'e
        currentRoutine = CoroutineRunner.Instance.Run(AnimateOut());
    }

    public void HideInstant()
    {
        currentPiece = null;

        if (rt == null) rt = GetComponent<RectTransform>();
        if (rt != null) rt.anchoredPosition = hiddenAnchoredPos;

        if (canvasGroup == null) canvasGroup = GetComponent<CanvasGroup>();
        if (canvasGroup != null)
        {
            canvasGroup.alpha = 0f;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;
        }

        // Если была запущена анимация на runner'e — отменим
        if (currentRoutine != null)
        {
            CoroutineRunner.Instance.Cancel(currentRoutine);
            currentRoutine = null;
        }

        gameObject.SetActive(false);
    }

    private IEnumerator AnimateIn()
    {
        float t = 0f;
        Vector2 start = (rt != null) ? rt.anchoredPosition : hiddenAnchoredPos;
        Vector2 end = shownAnchoredPos;
        float dur = Mathf.Max(0.0001f, slideDuration);

        if (canvasGroup != null)
        {
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;
        }

        while (t < dur)
        {
            t += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01(t / dur);
            if (rt != null) rt.anchoredPosition = Vector2.Lerp(start, end, p);
            if (canvasGroup != null) canvasGroup.alpha = p;
            yield return null;
        }

        if (rt != null) rt.anchoredPosition = end;
        if (canvasGroup != null)
        {
            canvasGroup.alpha = 1f;
            canvasGroup.interactable = true;
            canvasGroup.blocksRaycasts = true;
        }

        currentRoutine = null;
    }

    // AnimateOut: анимация скрытия, в конце деактивируем объект
    private IEnumerator AnimateOut()
    {
        if (rt == null) rt = GetComponent<RectTransform>();
        if (canvasGroup == null) canvasGroup = GetComponent<CanvasGroup>();

        float t = 0f;
        Vector2 start = (rt != null) ? rt.anchoredPosition : shownAnchoredPos;
        Vector2 end = hiddenAnchoredPos;
        float dur = Mathf.Max(0.0001f, slideDuration);

        if (canvasGroup != null)
        {
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;
        }

        while (t < dur)
        {
            t += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01(t / dur);
            if (rt != null) rt.anchoredPosition = Vector2.Lerp(start, end, p);
            if (canvasGroup != null) canvasGroup.alpha = 1f - p;
            yield return null;
        }

        if (rt != null) rt.anchoredPosition = end;
        if (canvasGroup != null)
        {
            canvasGroup.alpha = 0f;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;
        }

        gameObject.SetActive(false);
        currentRoutine = null;
    }
    #endregion

    public void UpdateVisuals()
    {
        if (currentPiece == null)
        {
            HideInstant();
            return;
        }

        // Header
        if (iconImage != null) iconImage.sprite = currentPiece.icon;
        if (nameText != null) nameText.text = currentPiece.GetDisplayName();
        if (typeText != null) typeText.text = currentPiece.pieceType.ToString();

        // Stats
        if (hpText != null) hpText.text = currentPiece.GetHPString();
        if (dmgText != null) dmgText.text = currentPiece.GetDamageString();
        if (physResText != null) physResText.text = currentPiece.GetPhysicalResistance().ToString();
        if (magResText != null) magResText.text = currentPiece.GetMagicResistance().ToString();

        if (manaText != null) manaText.text = currentPiece.GetManaString();
        if (moveCostText != null) moveCostText.text = currentPiece.GetMoveCostString();
        if (attackCostText != null) attackCostText.text = currentPiece.GetAttackCostString();

        // Available skills list (optional)
        RebuildAvailableSkills();

        // Assigned skills: keep runtime assignments if they exist, otherwise clear visuals
        RefreshAssignedVisuals();
    }

    void RebuildAvailableSkills()
    {
        foreach (var b in spawnedSkillButtons)
            if (b != null) Destroy(b.gameObject);
        spawnedSkillButtons.Clear();

        if (availableSkillsContent == null || skillButtonPrefab == null) return;
        if (currentPiece == null) return;

        var list = currentPiece.GetAvailableSkills();
        if (list == null) list = new List<SkillSO>();

        foreach (var s in list)
        {
            var btn = Instantiate(skillButtonPrefab, availableSkillsContent);
            btn.Init(s);
            btn.OnAssignClicked += (skill) => OnSkillAssignClicked(skill);
            btn.OnInfoClicked += (skill) => OnSkillInfoClicked(skill);
            spawnedSkillButtons.Add(btn);
        }
    }

    void RefreshAssignedVisuals()
    {
        // Active slots
        for (int i = 0; i < spawnedAssignedSlots.Count; i++)
        {
            var skill = (i < runtimeAssignedActive.Count) ? runtimeAssignedActive[i] : null;
            if (skill != null) spawnedAssignedSlots[i].SetSkill(skill);
            else spawnedAssignedSlots[i].SetEmpty();
        }

        // Ultimate
        if (spawnedUltimateSlot != null)
        {
            if (runtimeAssignedUltimate != null) spawnedUltimateSlot.SetSkill(runtimeAssignedUltimate);
            else spawnedUltimateSlot.SetEmpty();
        }
    }

    // Called when user presses "Assign" in the small available list (not in selector).
    void OnSkillAssignClicked(SkillSO skill)
    {
        OnRequestAssignSkill?.Invoke(skill);
    }

    void OnSkillInfoClicked(SkillSO skill)
    {
        Debug.Log($"Skill info requested: {skill?.GetDisplayName()}");
        // TODO: show a dedicated skill info popup — implement later
    }

    // Открыть селектор (popup) для выбора скилла для конкретного слота
    private void OpenSkillSelector(int slotIndex, bool isUltimate)
    {
        if (currentPiece == null) return;

        // Собираем список доступных (делаем копию)
        List<SkillSO> choices = new List<SkillSO>();
        if (isUltimate)
        {
            var ulist = currentPiece.GetAvailableUltimates();
            if (ulist != null && ulist.Count > 0) choices.AddRange(new List<SkillSO>(ulist)); // defensive copy
        }
        else
        {
            var list = currentPiece.GetAvailableSkills();
            if (list != null && list.Count > 0) choices.AddRange(new List<SkillSO>(list)); // defensive copy
        }

        // Если нет доступных скиллов — логируем, но всё равно попытаемся показать панель
        if (choices.Count == 0)
        {
            Debug.Log("[PieceDetailsPanel] OpenSkillSelector: no choices found — showing panel anyway to allow player action.");
        }

        // Ensure selector instance (создаём и активируем сразу)
        if (skillSelectorInstance == null && skillSelectorPanelPrefab != null)
        {
            skillSelectorInstance = Instantiate(skillSelectorPanelPrefab, transform.root);
            // На всякий случай убедимся, что объект активен
            skillSelectorInstance.gameObject.SetActive(true);
        }

        if (skillSelectorInstance != null)
        {
            int capturedIndex = slotIndex;
            bool capturedIsUlt = isUltimate;

            // Предикат: true если candidate уже назначен в одном из слотов (дубликат)
            Func<SkillSO, bool> isDuplicatePredicate = (candidate) =>
            {
                if (candidate == null) return false;
                string candKey = !string.IsNullOrEmpty(candidate.skillID) ? candidate.skillID : candidate.name;

                // check active slots
                foreach (var a in runtimeAssignedActive)
                {
                    if (a == null) continue;
                    string k = !string.IsNullOrEmpty(a.skillID) ? a.skillID : a.name;
                    if (k == candKey) return true;
                }

                // check ultimate
                if (runtimeAssignedUltimate != null)
                {
                    string uk = !string.IsNullOrEmpty(runtimeAssignedUltimate.skillID) ? runtimeAssignedUltimate.skillID : runtimeAssignedUltimate.name;
                    if (uk == candKey) return true;
                }

                return false;
            };

            skillSelectorInstance.Show(choices, (selectedSkill) =>
            {
                // Если выбран — ещё раз проверить дубликат (защита)
                if (isDuplicatePredicate != null && isDuplicatePredicate(selectedSkill))
                {
                    Debug.Log("[PieceDetailsPanel] Selected skill is already assigned (duplicate) — ignoring.");
                    return;
                }

                // Обновляем только конкретный слот (никаких глобальных вызовов)
                if (!capturedIsUlt)
                {
                    if (capturedIndex >= 0 && capturedIndex < runtimeAssignedActive.Count)
                    {
                        runtimeAssignedActive[capturedIndex] = selectedSkill;
                        spawnedAssignedSlots[capturedIndex].SetSkill(selectedSkill);
                        spawnedAssignedSlots[capturedIndex].PulseHighlight();
                    }
                }
                else
                {
                    runtimeAssignedUltimate = selectedSkill;
                    if (spawnedUltimateSlot != null)
                    {
                        spawnedUltimateSlot.SetSkill(selectedSkill);
                        spawnedUltimateSlot.PulseHighlight();
                    }
                }

                // Вызов события с информацией о слоте (далее внешний код вызовет AssignSkillToPiece(...) и т.д.)
                OnRequestAssignSkillToSlot?.Invoke(capturedIndex, capturedIsUlt, selectedSkill);

            }, isDuplicatePredicate); // <-- передаём предикат в селектор для блокировки Apply
        }
    }

    /// <summary>
    /// Внешний бекенд может вызвать это, чтобы установить назначенный скилл визуально (например, после загрузки).
    /// slotIndex — для active: 0..N-1 ; для ultimate — используйте slotIndex = 0 и isUltimate = true
    /// </summary>
    public void SetAssignedSkillInSlot(int slotIndex, bool isUltimate, SkillSO skill)
    {
        if (!isUltimate)
        {
            if (slotIndex < 0 || slotIndex >= runtimeAssignedActive.Count) return;
            runtimeAssignedActive[slotIndex] = skill;
            spawnedAssignedSlots[slotIndex].SetSkill(skill);
        }
        else
        {
            runtimeAssignedUltimate = skill;
            if (spawnedUltimateSlot != null) spawnedUltimateSlot.SetSkill(skill);
        }
    }

    public void ClearAssignedSkillInSlot(int slotIndex, bool isUltimate)
    {
        if (!isUltimate)
        {
            if (slotIndex < 0 || slotIndex >= runtimeAssignedActive.Count) return;
            runtimeAssignedActive[slotIndex] = null;
            spawnedAssignedSlots[slotIndex].SetEmpty();
        }
        else
        {
            runtimeAssignedUltimate = null;
            if (spawnedUltimateSlot != null) spawnedUltimateSlot.SetEmpty();
        }
    }

    public void OnResetToDefaultButton()
    {
        OnRequestResetToDefaults?.Invoke();
    }

    // Backwards-compatible event present earlier
    public Action OnRequestResetToDefaults;
}
