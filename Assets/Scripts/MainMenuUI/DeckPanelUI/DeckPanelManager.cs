using System;
using System.Reflection;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class DeckPanelManager : MonoBehaviour
{
    [Header("Prefabs / Roots")]
    public AvailablePieceButton pieceButtonPrefab;
    public DeckSlot slotPrefab;
    public Transform availableContent; // ScrollView > Viewport > Content
    public Transform slotsContainer;   // контейнер для верхних слотов (TopDeckArea)
    public Button clearAllButton;      // опционально
    [Header("Side switch UI")]
    public Button btnWhite;
    public Button btnBlack;

    // визуальные параметры
    public Color colorSelected = new Color(0.18f, 0.8f, 0.44f, 1f); // зелёный пример
    public Color colorNormal = Color.white;
    public float selectedScale = 1.05f;
    public float normalScale = 1.0f;

    [Header("Right panel")]
    [Tooltip("Перетянуть PieceDetailsPanel (UI справа).")]
    [SerializeField] private PieceDetailsPanel pieceDetailsPanel;

    [Header("Preset UI")]
    public Button[] presetLoadButtons = new Button[4]; // кнопки выбора активной колоды (1..4)

    [Header("Data")]
    public List<PieceDataSO> allPieces; // все доступные юниты
    public int topSlotsCount = 6;

    [Tooltip("Если хотите явно задать, какие PieceType соответствуют верхним слотам, заполните этот список. " +
             "Если оставить пустым — будут использованы первые topSlotsCount значений перечисления PieceType.")]
    public List<PieceType> slotTypes = new List<PieceType>();

    private DeckSlot selectedSlot;
    // Текущая выбранная сторона в UI: true = White, false = Black
    private bool currentIsWhite = true;
    private List<DeckSlot> slots = new();

    private void Start()
    {
        if (clearAllButton != null) clearAllButton.onClick.AddListener(ClearAllSlots);

        DeckManager.Instance?.InitDefaults(slotTypes);
        DeckManager.Instance?.LoadPresetsFromPrefs(slotTypes, allPieces);

        int savedActive = DeckManager.Instance != null ? DeckManager.Instance.GetSavedActivePresetIndex(currentIsWhite) : 0;
        DeckManager.Instance?.SetActivePresetIndex(savedActive, currentIsWhite);

        if (DeckManager.Instance != null)
            DeckManager.Instance.OnDeckChanged += OnDeckChangedHandler;

        // Подписываем кнопки пресетов (1..4)
        for (int i = 0; i < presetLoadButtons.Length; i++)
        {
            int idx = i;
            if (presetLoadButtons[i] != null)
            {
                presetLoadButtons[i].onClick.RemoveAllListeners();
                presetLoadButtons[i].onClick.AddListener(() => OnPresetLoadClicked(idx));
            }
        }

        BuildSlots();
        BuildAvailableList();
        UpdatePresetButtonHighlights();
        UpdateSideButtonsVisual();

        try
        {
            // если DeckManager уже есть — попросим его прислать текущее состояние
            OnDeckChangedHandler(currentIsWhite);
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[DeckPanelManager] Exception while forcing OnDeckChangedHandler at Start: " + ex);
        }

        // --- NEW: подписка PieceDetailsPanel событий (если панель привязана в инспекторе)
        if (pieceDetailsPanel != null)
        {
            // legacy
            pieceDetailsPanel.OnRequestAssignSkill += HandleAssignSkillRequested;
            pieceDetailsPanel.OnRequestRemoveAssignedSlot += HandleRemoveAssignedSkillRequested;
            pieceDetailsPanel.OnRequestResetToDefaults += HandleRequestResetToDefaults;

            // new (slot-aware) events
            pieceDetailsPanel.OnRequestAssignSkillToSlot += HandleAssignSkillToSlot;
            pieceDetailsPanel.OnRequestRemoveAssignedSlotWithFlag += HandleRemoveAssignedSlotWithFlag;
        }
    }

    private void BuildSlots()
    {
        foreach (Transform t in slotsContainer) Destroy(t.gameObject);
        slots.Clear();

        PieceType[] enumTypes = (PieceType[])Enum.GetValues(typeof(PieceType));

        for (int i = 0; i < topSlotsCount; i++)
        {
            var s = Instantiate(slotPrefab, slotsContainer);

            PieceType typeForSlot;
            if (slotTypes != null && slotTypes.Count > i)
                typeForSlot = slotTypes[i];
            else
                typeForSlot = i < enumTypes.Length ? enumTypes[i] : enumTypes[0];

            s.Init(typeForSlot, currentIsWhite);
            s.OnSlotClicked += OnSlotSelected;

            var existing = DeckManager.Instance.GetPieceData(typeForSlot, currentIsWhite);
            if (existing != null) s.AssignPiece(existing);

            slots.Add(s);
        }

        DeselectSlot();
    }

    private void BuildAvailableList()
    {
        foreach (Transform t in availableContent) Destroy(t.gameObject);

        foreach (var p in allPieces)
        {
            var btn = Instantiate(pieceButtonPrefab, availableContent);
            btn.Init(p);
            btn.OnClicked += OnAvailablePieceClicked;
        }
    }

    private void OnAvailablePieceClicked(PieceDataSO piece)
    {
        if (selectedSlot != null)
        {
            bool ok = selectedSlot.AssignPiece(piece, notifyManager: true); // notifyManager=true, пользователь инициировал
            if (ok)
            {
                // Сохраняем и обновляем подсветки — slot остаётся выбранным
                UpdateSlotHighlights();
                AutoSaveActivePreset();

                // Показываем детали назначенной фигуры справа
                pieceDetailsPanel?.ShowFor(piece);
            }
            else
            {
                selectedSlot.PlayInvalidFeedback();
                UpdateSlotHighlights();
            }
            return;
        }

        var free = slots.Find(s => s.GetAssigned() == null && s.slotType == piece.pieceType);
        if (free != null)
        {
            free.AssignPiece(piece, notifyManager: true);
            AutoSaveActivePreset();

            // Выделим этот слот и покажем панель
            selectedSlot = free;
            UpdateSlotHighlights();
            pieceDetailsPanel?.ShowFor(piece);
            return;
        }

        var replace = slots.Find(s => s.slotType == piece.pieceType);
        if (replace != null)
        {
            replace.AssignPiece(piece, notifyManager: true);
            AutoSaveActivePreset();

            // Выделим заменённый слот и покажем панель
            selectedSlot = replace;
            UpdateSlotHighlights();
            pieceDetailsPanel?.ShowFor(piece);
            return;
        }

        if (slots.Count > 0)
            slots[0].PlayInvalidFeedback();
    }

    private void OnSlotSelected(DeckSlot slot)
    {
        Debug.Log($"[DeckPanel] OnSlotSelected called. slot == null? {slot == null}");

        if (selectedSlot == slot)
        {
            DeselectSlot();
            pieceDetailsPanel?.Hide();
            Debug.Log("[DeckPanel] Deselecting slot, hiding details.");
            return;
        }

        selectedSlot = slot;
        UpdateSlotHighlights();

        // Попробуем получить назначенное значение из самого слота
        var assigned = selectedSlot?.GetAssigned();
        Debug.Log($"[DeckPanel] selectedSlot.GetAssigned() returned {(assigned == null ? "null" : assigned.GetDisplayName())}");

        // Если в слоте пусто, попробуем прочитать данные из DeckManager (источник правды)
        if (assigned == null)
        {
            var dm = DeckManager.Instance;
            if (dm != null && selectedSlot != null)
            {
                try
                {
                    var fromDM = dm.GetPieceData(selectedSlot.slotType, currentIsWhite);
                    if (fromDM != null)
                    {
                        assigned = fromDM;
                        // Обновим визуал слота, чтобы он соответствовал данным (без отправки уведомлений)
                        selectedSlot.SetVisualOnly(fromDM);
                        Debug.Log($"[DeckPanel] Pulled piece '{fromDM.GetDisplayName()}' from DeckManager and set visual on slot.");
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("[DeckPanel] Error while trying to fetch piece from DeckManager in OnSlotSelected: " + ex);
                }
            }
        }

        // Теперь, если у нас есть assigned (либо из слота, либо из DeckManager) — показываем панель
        if (assigned != null)
        {
            Debug.Log("[DeckPanel] Showing PieceDetailsPanel for: " + assigned.GetDisplayName());
            if (pieceDetailsPanel != null)
            {
                pieceDetailsPanel.ShowFor(assigned);
                // После показа — подгрузим назначённые скилы из DeckManager и отобразим их
                TryPopulateAssignedSkillsToPanel(assigned.pieceType);
            }
        }
        else
        {
            Debug.Log("[DeckPanel] Slot clicked but no piece assigned — showing empty details panel.");
            if (pieceDetailsPanel != null)
            {
                pieceDetailsPanel.ShowFor(null);
            }
        }
    }

    private void OnPresetLoadClicked(int index)
    {
        DeckManager.Instance?.SetActivePresetIndex(index, currentIsWhite);
        UpdatePresetButtonHighlights(); // теперь подсветка меняется сразу
    }

    private void OnDeckChangedHandler(bool changedIsWhite)
    {
        if (changedIsWhite != currentIsWhite) return;

        // Обновляем визуалы слотов без уведомления DeckManager (чтобы избежать рекурсии)
        foreach (var s in slots)
        {
            var existing = DeckManager.Instance.GetPieceData(s.slotType, currentIsWhite);
            if (existing != null) s.SetVisualOnly(existing);
            else s.ClearVisualOnly();
        }

        // Если есть выбранный слот — обновляем правую панель по нему
        if (selectedSlot != null)
        {
            var cur = selectedSlot.GetAssigned();
            if (cur != null)
            {
                // Показываем данные фигуры в правой панели
                pieceDetailsPanel?.ShowFor(cur);

                // Попробуем получить назначенные скилы и заполнить панель
                TryPopulateAssignedSkillsToPanel(cur.pieceType);
            }
            else
            {
                pieceDetailsPanel?.Hide();
            }
        }

        // обновляем подсветку пресетов
        UpdatePresetButtonHighlights();
    }

    // Обработчик — пользователь в панели просит назначить SkillSO
    private void HandleAssignSkillRequested(SkillSO skill)
    {
        if (skill == null) return;

        if (selectedSlot != null)
        {
            // fallback: assign to slot 0 if no slot info provided
            DeckManager.Instance?.AssignSkillToPiece(selectedSlot.slotType, 0, false, skill, currentIsWhite);
            TryPopulateAssignedSkillsToPanel(selectedSlot.slotType);
        }
        else
        {
            Debug.LogWarning("AssignSkill requested but no slot selected. Select a slot in the deck first.");
        }
    }

    // Обработчик — пользователь в панели просит удалить назначение в конкретном слоте (index)
    private void HandleRemoveAssignedSkillRequested(int slotIndex)
    {
        if (selectedSlot == null)
        {
            Debug.LogWarning("RemoveAssignedSkill requested but no slot selected.");
            return;
        }

        // Try to call DeckManager.RemoveAssignedSkillFromPiece(PieceType, int)
        bool invoked = TryInvokeDeckManagerRemoveAssignedSkill(selectedSlot.slotType, slotIndex);
        if (!invoked)
        {
            Debug.LogWarning("RemoveAssignedSkill requested but DeckManager.RemoveAssignedSkillFromPiece not found. Implement backend method to handle removal.");
        }
    }

    // Обработчик сброса в панельке
    private void HandleRequestResetToDefaults()
    {
        if (selectedSlot == null)
        {
            Debug.LogWarning("ResetToDefaults requested but no slot selected.");
            return;
        }

        // Попробуем вызвать DeckManager.ResetPieceAssignedSkills(PieceType) или похожий метод, если есть.
        var dm = DeckManager.Instance;
        if (dm != null)
        {
            var method = dm.GetType().GetMethod("ResetAssignedSkillsForPiece", BindingFlags.Public | BindingFlags.Instance)
                         ?? dm.GetType().GetMethod("ResetPieceAssignedSkills", BindingFlags.Public | BindingFlags.Instance);

            if (method != null)
            {
                method.Invoke(dm, new object[] { selectedSlot.slotType });
            }
            else
            {
                Debug.LogWarning("Reset requested but no suitable method found on DeckManager (ResetAssignedSkillsForPiece/ResetPieceAssignedSkills).");
            }
        }
    }

    // Handler: Panel requests assignment to specific slot
    private void HandleAssignSkillToSlot(int slotIndex, bool isUltimate, SkillSO skill)
    {
        if (selectedSlot == null)
        {
            Debug.LogWarning("HandleAssignSkillToSlot: no slot selected.");
            return;
        }

        var dm = DeckManager.Instance;
        if (dm == null)
        {
            Debug.LogWarning("HandleAssignSkillToSlot: DeckManager missing.");
            return;
        }

        // Call the new DeckManager API (pieceType, slotIndex, isUltimate, skill, currentIsWhite)
        dm.AssignSkillToPiece(selectedSlot.slotType, slotIndex, isUltimate, skill, currentIsWhite);

        // After assignment DeckManager will fire OnDeckChanged -> OnDeckChangedHandler will refresh UI,
        // but also force-update the details panel for current piece to reflect change immediately.
        TryPopulateAssignedSkillsToPanel(selectedSlot.slotType);
    }

    // Handler: Panel requests removal from a specific slot (we reuse AssignSkillToPiece with null)
    private void HandleRemoveAssignedSlotWithFlag(int slotIndex, bool isUltimate)
    {
        if (selectedSlot == null)
        {
            Debug.LogWarning("HandleRemoveAssignedSlotWithFlag: no slot selected.");
            return;
        }

        var dm = DeckManager.Instance;
        if (dm == null)
        {
            Debug.LogWarning("HandleRemoveAssignedSlotWithFlag: DeckManager missing.");
            return;
        }

        // Set null to remove
        dm.AssignSkillToPiece(selectedSlot.slotType, slotIndex, isUltimate, null, currentIsWhite);

        // Refresh panel visuals
        TryPopulateAssignedSkillsToPanel(selectedSlot.slotType);
    }

    // Попытка рефлексивно вызвать AssignSkillToPiece(PieceType, SkillSO)
    // возвращает true если метод найден и вызван
    private bool TryInvokeDeckManagerAssignSkill(PieceType pieceType, SkillSO skill)
    {
        var dm = DeckManager.Instance;
        if (dm == null) return false;

        // Ищем метод с сигнатурой (PieceType, SkillSO)
        var method = dm.GetType().GetMethod("AssignSkillToPiece", BindingFlags.Public | BindingFlags.Instance)
                  ?? dm.GetType().GetMethod("AssignSkillToSelectedPiece", BindingFlags.Public | BindingFlags.Instance);

        if (method != null)
        {
            try
            {
                method.Invoke(dm, new object[] { pieceType, skill });
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"Exception invoking AssignSkill method: {ex}");
                return false;
            }
        }

        return false;
    }

    // Попытка рефлексивно вызвать RemoveAssignedSkillFromPiece(PieceType, int)
    private bool TryInvokeDeckManagerRemoveAssignedSkill(PieceType pieceType, int slotIndex)
    {
        var dm = DeckManager.Instance;
        if (dm == null) return false;

        var method = dm.GetType().GetMethod("RemoveAssignedSkillFromPiece", BindingFlags.Public | BindingFlags.Instance)
                  ?? dm.GetType().GetMethod("RemoveAssignedSkill", BindingFlags.Public | BindingFlags.Instance);

        if (method != null)
        {
            try
            {
                method.Invoke(dm, new object[] { pieceType, slotIndex });
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"Exception invoking RemoveAssignedSkill method: {ex}");
                return false;
            }
        }

        return false;
    }

    // Попытка получить назначенные скилы через рефлексию и показать их в панели.
    // Ожидается метод на DeckManager: List<SkillSO> GetAssignedSkillsFor(PieceType pieceType)
    private void TryPopulateAssignedSkillsToPanel(PieceType pieceType)
    {
        var dm = DeckManager.Instance;
        if (dm == null || pieceDetailsPanel == null) return;

        // 1) Попытаемся получить назначенные обычные скиллы для текущего активного пресета
        List<SkillSO> activeList = null;
        try
        {
            activeList = dm.GetAssignedSkillsFor(pieceType, currentIsWhite);
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[DeckPanel] GetAssignedSkillsFor threw: " + ex);
            activeList = new List<SkillSO>();
        }

        // 2) Получаем назначённую ульту (если есть)
        SkillSO ultimate = null;
        try
        {
            ultimate = dm.GetAssignedUltimateFor(pieceType, currentIsWhite);
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[DeckPanel] GetAssignedUltimateFor threw: " + ex);
            ultimate = null;
        }

        // 3) Заполняем UI: active slots (0..assignedActive-1) и ultimate slot
        int activeCount = pieceDetailsPanel != null ? pieceDetailsPanel.assignedActiveSlotsCount : 0;

        for (int i = 0; i < activeCount; i++)
        {
            SkillSO skill = (activeList != null && i < activeList.Count) ? activeList[i] : null;
            pieceDetailsPanel.SetAssignedSkillInSlot(i, false, skill);
        }

        // Ultimate (slotIndex 0 in ultimate container)
        pieceDetailsPanel.SetAssignedSkillInSlot(0, true, ultimate);
    }

    private void AutoSaveActivePreset()
    {
        if (DeckManager.Instance == null) return;
        int active = DeckManager.Instance.GetSavedActivePresetIndex(currentIsWhite);
        DeckManager.Instance.SavePreset(active, currentIsWhite, slotTypes);
    }

    private void UpdateSlotHighlights()
    {
        foreach (var s in slots) s.Highlight(s == selectedSlot);
    }

    private void DeselectSlot()
    {
        selectedSlot = null;
        foreach (var s in slots) s.Highlight(false);

        // Скрываем правую панель при снятии выбора
        pieceDetailsPanel?.Hide();
    }

    public void ClearAllSlots()
    {
        foreach (var s in slots) s.ClearSlot();
        AutoSaveActivePreset();
    }

    private void UpdatePresetButtonHighlights()
    {
        int active = DeckManager.Instance != null ? DeckManager.Instance.GetSavedActivePresetIndex(currentIsWhite) : 0;

        for (int i = 0; i < presetLoadButtons.Length; i++)
        {
            var btn = presetLoadButtons[i];
            if (btn == null) continue;

            var img = btn.GetComponent<Image>();
            if (img == null) continue;

            img.color = (i == active)
                ? new Color(0.75f, 0.9f, 1f) // подсветка активной
                : Color.white;
        }
    }

    /// <summary>
    /// Переключает UI DeckPanel между белой и чёрной сторонами.
    /// Вызывать из кнопок UI (MainMenuUIManager / прямой OnClick).
    /// </summary>
    public void SwitchSide(bool showWhite)
    {
        if (currentIsWhite == showWhite) return;
        currentIsWhite = showWhite;
        UpdateSideButtonsVisual();

        // Установим активный пресет для новой стороны
        if (DeckManager.Instance != null)
        {
            int saved = DeckManager.Instance.GetSavedActivePresetIndex(currentIsWhite);
            DeckManager.Instance.SetActivePresetIndex(saved, currentIsWhite);
        }

        UpdatePresetButtonHighlights();

        // сообщаем панели, какая сейчас сторона
        if (pieceDetailsPanel != null)
        {
            pieceDetailsPanel.SetSide(currentIsWhite);
            // ключевая строка — заставляем панель сразу подгрузить данные для текущей стороны
            pieceDetailsPanel.RefreshForCurrentSide();
        }

        // обновляем слоты/список (обычно OnDeckChangedHandler делает это)
        try { OnDeckChangedHandler(currentIsWhite); } catch { }
    }

    private void UpdateSideButtonsVisual()
    {
        if (btnWhite != null && btnBlack != null)
        {
            // Получаем image компонентов
            var imgW = btnWhite.GetComponent<Image>();
            var imgB = btnBlack.GetComponent<Image>();

            // Цвета
            if (imgW != null) imgW.color = currentIsWhite ? colorSelected : colorNormal;
            if (imgB != null) imgB.color = currentIsWhite ? colorNormal : colorSelected;

            // Scale
            btnWhite.transform.localScale = currentIsWhite ? Vector3.one * selectedScale : Vector3.one * normalScale;
            btnBlack.transform.localScale = currentIsWhite ? Vector3.one * normalScale : Vector3.one * selectedScale;

            // Optional: change interactable state to prevent double-tap
            btnWhite.interactable = !currentIsWhite ? true : false;
            btnBlack.interactable = currentIsWhite ? true : false;
        }
    }

    // ------------------ Обязательно: отписка в OnDestroy ------------------
    private void OnDestroy()
    {
        if (DeckManager.Instance != null)
            DeckManager.Instance.OnDeckChanged -= OnDeckChangedHandler;

        if (pieceDetailsPanel != null)
        {
            pieceDetailsPanel.OnRequestAssignSkill -= HandleAssignSkillRequested;
            pieceDetailsPanel.OnRequestRemoveAssignedSlot -= HandleRemoveAssignedSkillRequested;
            pieceDetailsPanel.OnRequestResetToDefaults -= HandleRequestResetToDefaults;

            pieceDetailsPanel.OnRequestAssignSkillToSlot -= HandleAssignSkillToSlot;
            pieceDetailsPanel.OnRequestRemoveAssignedSlotWithFlag -= HandleRemoveAssignedSlotWithFlag;
        }
    }
}