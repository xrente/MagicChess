using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using UnityEngine;

[Serializable]
public class PresetEntryDTO
{
    public int pieceType;     // cast from PieceType
    public string pieceName;  // asset name (PieceDataSO.name)
}

[Serializable]
public class PresetWrapperDTO
{
    public PresetEntryDTO[] entries;
}

public class DeckManager : MonoBehaviour
{
    public static DeckManager Instance;

    // Основные колоды (runtime)
    private Dictionary<PieceType, PieceDataSO> whiteDeck = new();
    private Dictionary<PieceType, PieceDataSO> blackDeck = new();

    // Дефолтные (заполняются в инспекторе; порядок должен соответствовать slotTypes в DeckPanel)
    [Header("Defaults (для Init) - порядок соответствует slotTypes в DeckPanel)")]
    public List<PieceDataSO> defaultWhiteDeck = new();
    public List<PieceDataSO> defaultBlackDeck = new();

    // Пресеты — храним 4 пресета для каждой команды (runtime).
    // Каждый пресет — словарь PieceType -> PieceDataSO
    private readonly List<Dictionary<PieceType, PieceDataSO>> whitePresets = new();
    private readonly List<Dictionary<PieceType, PieceDataSO>> blackPresets = new();

    private Dictionary<PieceType, List<SkillSO>> assignedSkillsWhite = new Dictionary<PieceType, List<SkillSO>>();
    private Dictionary<PieceType, List<SkillSO>> assignedSkillsBlack = new Dictionary<PieceType, List<SkillSO>>();

    // runtime cache for ultimates
    private Dictionary<PieceType, SkillSO> assignedUltimateWhite = new Dictionary<PieceType, SkillSO>();
    private Dictionary<PieceType, SkillSO> assignedUltimateBlack = new Dictionary<PieceType, SkillSO>();

    public int activeSlotsCount = 3; // количество активных слотов в игре (конфигурируемое)

    // активный пресет (индекс 0..3)
    private int activeWhitePresetIndex = 0;
    private int activeBlackPresetIndex = 0;

    public event Action<bool> OnDeckChanged; // аргумент = isWhite (true = белая колода изменена)

    private const string PREF_KEY_PRESET = "Preset_{0}_{1}"; // {W/B}, {index}
    private const string PREF_KEY_ACTIVE = "ActivePreset_{0}"; // {W/B}

    private List<PresetDTO> whitePresetData = new List<PresetDTO>();
    private List<PresetDTO> blackPresetData = new List<PresetDTO>();

    private const string PREF_KEY_PRESET_SKILLS = "DeckPresetSkills_{0}_{1}"; // {W/B}, {index}

    public bool IsInitialized { get; private set; } = false;

    private void Awake()
    {
        SkillDatabase.BuildIndex();

        // Устанавливаем Instance раньше, чтобы другие классы могли к нему обращаться при инициализации
        if (Instance == null) Instance = this;
        else { Destroy(gameObject); return; }

        DontDestroyOnLoad(gameObject); // DeckManager должен переживать сцены

        // Инициализируем места под пресеты (4 шт)
        for (int i = 0; i < 4; i++)
        {
            whitePresets.Add(new Dictionary<PieceType, PieceDataSO>());
            blackPresets.Add(new Dictionary<PieceType, PieceDataSO>());
        }

        // Загружаем DTO-пресеты (только DTO + память), но НЕ пытаемся синхронизировать runtime-словарь,
        // потому что рабочие колоды (whiteDeck/blackDeck) ещё могут быть пусты.
        LoadAllPresetDTOsFromPrefs();

        // Загрузим сохранённые индексы (если есть)
        activeWhitePresetIndex = PlayerPrefs.GetInt(string.Format(PREF_KEY_ACTIVE, "W"), 0);
        activeBlackPresetIndex = PlayerPrefs.GetInt(string.Format(PREF_KEY_ACTIVE, "B"), 0);

        // Можно выставить флаг инициализации здесь, однако окончательная ready-state наступит после InitDefaults
        // IsInitialized = true;  // НЕ выставляем здесь — лучше выставить после InitDefaults
    }

    // Получить текущую карту по типу (как раньше)
    public PieceDataSO GetPieceData(PieceType type, bool isWhite)
    {
        if (isWhite) return whiteDeck.TryGetValue(type, out var p) ? p : null;
        else return blackDeck.TryGetValue(type, out var p2) ? p2 : null;
    }

    // Установить/удалить запись (обновлённый вариант от тебя)
    public void SetPieceFor(PieceType type, PieceDataSO pieceData, bool isWhite, bool raiseEvent = true)
    {
        var dict = isWhite ? whiteDeck : blackDeck;

        // если фактически не меняем — не триггерим лишнего
        if (dict.TryGetValue(type, out var existing) && existing == pieceData)
        {
            return;
        }

        if (pieceData == null)
        {
            if (dict.ContainsKey(type)) dict.Remove(type);
        }
        else
        {
            dict[type] = pieceData;
        }

        if (raiseEvent)
            OnDeckChanged?.Invoke(isWhite);
    }

    public Dictionary<PieceType, PieceDataSO> GetDeck(bool isWhite)
    {
        return isWhite ? new Dictionary<PieceType, PieceDataSO>(whiteDeck)
                       : new Dictionary<PieceType, PieceDataSO>(blackDeck);
    }

    public void ClearDeck(bool isWhite)
    {
        if (isWhite) whiteDeck.Clear(); else blackDeck.Clear();
        OnDeckChanged?.Invoke(isWhite);
    }

    // Инициализация дефолтов — вызывается из DeckPanelManager после того как известен порядок slotTypes
    public void InitDefaults(List<PieceType> slotTypes)
    {
        if (slotTypes == null || slotTypes.Count == 0) return;

        // Если колода пуста — заполняем дефолтами (useful for first run)
        if (whiteDeck.Count == 0 && defaultWhiteDeck != null && defaultWhiteDeck.Count > 0)
        {
            int c = Math.Min(defaultWhiteDeck.Count, slotTypes.Count);
            for (int i = 0; i < c; i++)
            {
                var type = slotTypes[i];
                var p = defaultWhiteDeck[i];
                if (p != null) whiteDeck[type] = p;
            }
        }

        if (blackDeck.Count == 0 && defaultBlackDeck != null && defaultBlackDeck.Count > 0)
        {
            int c = Math.Min(defaultBlackDeck.Count, slotTypes.Count);
            for (int i = 0; i < c; i++)
            {
                var type = slotTypes[i];
                var p = defaultBlackDeck[i];
                if (p != null) blackDeck[type] = p;
            }
        }

        // Оповестим UI о том, что колоды инициализированы
        OnDeckChanged?.Invoke(true);
        OnDeckChanged?.Invoke(false);

        // Синхронизируем runtime-назначения из активных DTO теперь, когда whiteDeck/blackDeck заполнены
        SyncRuntimeAssignedFromActivePreset(true);
        SyncRuntimeAssignedFromActivePreset(false);

        IsInitialized = true;
    }

    // Сохранить текущую конфигурацию как пресет (индекс 0..3)
    // теперь также пишем в PlayerPrefs (сериализация)
    public void SavePreset(int presetIndex, bool isWhite, List<PieceType> slotTypes)
    {
        if (presetIndex < 0 || presetIndex >= 4) return;
        var target = isWhite ? whitePresets[presetIndex] : blackPresets[presetIndex];
        target.Clear();

        foreach (var st in slotTypes)
        {
            var piece = GetPieceData(st, isWhite);
            if (piece != null) target[st] = piece;
        }

        // Сериализуем в PlayerPrefs
        PersistPresetToPlayerPrefs(presetIndex, isWhite, target);

        Debug.Log($"DeckManager: saved preset {presetIndex + 1} for {(isWhite ? "White" : "Black")}");
    }

    // Загрузить пресет — перезаписывает текущую колоду
    public void LoadPreset(int presetIndex, bool isWhite)
    {
        if (presetIndex < 0 || presetIndex >= 4) return;
        var preset = isWhite ? whitePresets[presetIndex] : blackPresets[presetIndex];

        var dict = isWhite ? whiteDeck : blackDeck;
        dict.Clear();

        foreach (var kv in preset)
        {
            dict[kv.Key] = kv.Value;
        }

        SyncRuntimeAssignedFromActivePreset(isWhite);
        OnDeckChanged?.Invoke(isWhite);
        Debug.Log($"DeckManager: loaded preset {presetIndex + 1} for {(isWhite ? "White" : "Black")}");
    }

    // Возвращает копию пресета для UI (если нужен)
    public Dictionary<PieceType, PieceDataSO> GetPreset(int presetIndex, bool isWhite)
    {
        if (presetIndex < 0 || presetIndex >= 4) return new Dictionary<PieceType, PieceDataSO>();
        var src = isWhite ? whitePresets[presetIndex] : blackPresets[presetIndex];
        return new Dictionary<PieceType, PieceDataSO>(src);
    }

    // -------------------- Persistence helpers --------------------

    private string GetPresetKey(int presetIndex, bool isWhite)
    {
        return string.Format(PREF_KEY_PRESET, isWhite ? "W" : "B", presetIndex);
    }

    private void PersistPresetToPlayerPrefs(int presetIndex, bool isWhite, Dictionary<PieceType, PieceDataSO> presetDict)
    {
        var list = new List<PresetEntryDTO>();
        foreach (var kv in presetDict)
        {
            var dto = new PresetEntryDTO
            {
                pieceType = (int)kv.Key,
                pieceName = kv.Value != null ? kv.Value.name : ""
            };
            list.Add(dto);
        }

        var wrapper = new PresetWrapperDTO { entries = list.ToArray() };
        string json = JsonUtility.ToJson(wrapper);
        PlayerPrefs.SetString(GetPresetKey(presetIndex, isWhite), json);
        PlayerPrefs.Save();
    }

    /// <summary>
    /// Вызывается из DeckPanelManager после того как известен список slotTypes и allPieces:
    /// восстанавливает в памяти whitePresets/blackPresets из PlayerPrefs (по именам assets).
    /// </summary>
    public void LoadPresetsFromPrefs(List<PieceType> slotTypes, List<PieceDataSO> allPieces)
    {
        if (slotTypes == null || allPieces == null) return;

        for (int i = 0; i < 4; i++)
        {
            // WHITE
            string keyW = GetPresetKey(i, true);
            if (PlayerPrefs.HasKey(keyW))
            {
                // старый код десериализации (как был) — используем allPieces для сопоставления по имени
                var json = PlayerPrefs.GetString(keyW);
                var wrapper = JsonUtility.FromJson<PresetWrapperDTO>(json);
                whitePresets[i].Clear();
                if (wrapper != null && wrapper.entries != null)
                {
                    foreach (var e in wrapper.entries)
                    {
                        var found = allPieces.Find(p => p != null && p.name == e.pieceName);
                        if (found != null)
                            whitePresets[i][(PieceType)e.pieceType] = found;
                    }
                }
            }
            else
            {
                // Нет сохранений — заполняем дефолтной колодой (defaultWhiteDeck) для всех preset'ов
                whitePresets[i].Clear();
                if (defaultWhiteDeck != null && defaultWhiteDeck.Count > 0)
                {
                    int c = Math.Min(defaultWhiteDeck.Count, slotTypes.Count);
                    for (int j = 0; j < c; j++)
                    {
                        var type = slotTypes[j];
                        var p = defaultWhiteDeck[j];
                        if (p != null) whitePresets[i][type] = p;
                    }
                }
                // Сохраняем созданный пресет в PlayerPrefs, чтобы дальше считалось "существующим"
                PersistPresetToPlayerPrefs(i, true, whitePresets[i]);
            }

            // BLACK (аналогично, но можно оставить без UI)
            string keyB = GetPresetKey(i, false);
            if (PlayerPrefs.HasKey(keyB))
            {
                var json = PlayerPrefs.GetString(keyB);
                var wrapper = JsonUtility.FromJson<PresetWrapperDTO>(json);
                blackPresets[i].Clear();
                if (wrapper != null && wrapper.entries != null)
                {
                    foreach (var e in wrapper.entries)
                    {
                        var found = allPieces.Find(p => p != null && p.name == e.pieceName);
                        if (found != null)
                            blackPresets[i][(PieceType)e.pieceType] = found;
                    }
                }
            }
            else
            {
                blackPresets[i].Clear();
                if (defaultBlackDeck != null && defaultBlackDeck.Count > 0)
                {
                    int c = Math.Min(defaultBlackDeck.Count, slotTypes.Count);
                    for (int j = 0; j < c; j++)
                    {
                        var type = slotTypes[j];
                        var p = defaultBlackDeck[j];
                        if (p != null) blackPresets[i][type] = p;
                    }
                }
                PersistPresetToPlayerPrefs(i, false, blackPresets[i]);
            }
        }

        Debug.Log("DeckManager: Loaded (or initialized) presets from PlayerPrefs/defaults.");
    }

    // -------------------- Active preset handling --------------------

    public int GetSavedActivePresetIndex(bool isWhite)
    {
        return isWhite ? activeWhitePresetIndex : activeBlackPresetIndex;
    }

    /// <summary>
    /// Устанавливает активный пресет: сохраняет индекс в PlayerPrefs и загружает сам пресет в рабочую колоду.
    /// </summary>
    public void SetActivePresetIndex(int presetIndex, bool isWhite)
    {
        if (presetIndex < 0 || presetIndex >= 4) return;

        if (isWhite)
        {
            activeWhitePresetIndex = presetIndex;
            PlayerPrefs.SetInt(string.Format(PREF_KEY_ACTIVE, "W"), presetIndex);
        }
        else
        {
            activeBlackPresetIndex = presetIndex;
            PlayerPrefs.SetInt(string.Format(PREF_KEY_ACTIVE, "B"), presetIndex);
        }
        PlayerPrefs.Save();

        // Попробуем загрузить пресет в рабочую колоду (если он есть)
        LoadPreset(presetIndex, isWhite);
        // Синхронизируем runtime-назначения для нового активного пресета
        SyncRuntimeAssignedFromActivePreset(isWhite);
    }

    private void EnsurePresetDataInitialized(bool isWhite)
    {
        var list = isWhite ? whitePresetData : blackPresetData;
        if (list == null)
        {
            if (isWhite) whitePresetData = new List<PresetDTO>();
            else blackPresetData = new List<PresetDTO>();
            list = isWhite ? whitePresetData : blackPresetData;
        }

        // create 4 placeholders if missing
        while (list.Count < 4)
        {
            var p = new PresetDTO { presetIndex = list.Count };
            list.Add(p);
        }
    }

    private string GetPresetSkillsKey(int presetIndex, bool isWhite)
    {
        return string.Format(PREF_KEY_PRESET_SKILLS, isWhite ? "W" : "B", presetIndex);
    }

    private void SavePresetDto(PresetDTO preset, bool isWhite)
    {
        if (preset == null) return;
        var key = GetPresetSkillsKey(preset.presetIndex, isWhite);
        try
        {
            var json = JsonUtility.ToJson(preset);
            PlayerPrefs.SetString(key, json);
            PlayerPrefs.Save();
        }
        catch (System.Exception ex)
        {
            Debug.LogError("DeckManager: Failed to save preset DTO: " + ex);
        }
    }

    private PresetDTO LoadPresetDtoFromPrefs(int presetIndex, bool isWhite)
    {
        var key = GetPresetSkillsKey(presetIndex, isWhite);
        if (!PlayerPrefs.HasKey(key)) return null;
        var json = PlayerPrefs.GetString(key);
        try
        {
            var dto = JsonUtility.FromJson<PresetDTO>(json);
            return dto;
        }
        catch (System.Exception ex)
        {
            Debug.LogError("DeckManager: Failed to parse preset DTO JSON: " + ex);
            return null;
        }
    }

    // ----------------- Публичный API: получение/назначение/загрузка -----------------

    /// <summary>
    /// Вернуть PresetDTO текущего активного пресета для белых/чёрных.
    /// </summary>
    public PresetDTO GetActivePresetDto(bool isWhite)
    {
        EnsurePresetDataInitialized(isWhite);
        int idx = isWhite ? activeWhitePresetIndex : activeBlackPresetIndex;
        var list = isWhite ? whitePresetData : blackPresetData;

        if (idx >= 0 && idx < list.Count)
            return list[idx];

        // fallback: ensure list length and return index 0
        if (list.Count > 0) return list[0];
        // should never reach here, but create & return new dto
        var p = new PresetDTO { presetIndex = 0 };
        list.Add(p);
        return p;
    }

    /// <summary>
    /// Load preset DTO from PlayerPrefs into memory (for given presetIndex).
    /// </summary>
    public void LoadPresetDto(int presetIndex, bool isWhite)
    {
        EnsurePresetDataInitialized(isWhite);
        var dto = LoadPresetDtoFromPrefs(presetIndex, isWhite);
        var list = isWhite ? whitePresetData : blackPresetData;
        if (dto != null)
        {
            dto.presetIndex = presetIndex;
            list[presetIndex] = dto;
        }
        // Если мы загрузили DTO для активного пресета — синхронизируем runtime-словарь
        int activeIdx = isWhite ? activeWhitePresetIndex : activeBlackPresetIndex;
        if (presetIndex == activeIdx)
        {
            SyncRuntimeAssignedFromActivePreset(isWhite);
        }

        else
        {
            // keep existing or empty
            //if (list[presetIndex] == null) list[presetIndex] = new PresetDTO { presetIndex = presetIndex };
        }
    }

    /// <summary>
    /// Assign skill to piece in current active preset.
    /// Now also syncs runtime-assigned map so UI/flow that reads runtime data
    /// immediately sees the change (prevents UI overwrite after DTO save).
    /// </summary>
    public void AssignSkillToPiece(PieceType pieceType, int slotIndex, bool isUltimate, SkillSO skill, bool isWhite)
    {
        var piece = GetPieceData(pieceType, isWhite);
        if (piece == null)
        {
            Debug.LogWarning($"AssignSkillToPiece: piece not found for {pieceType} isWhite={isWhite}");
            return;
        }

        EnsurePresetDataInitialized(isWhite);
        var active = GetActivePresetDto(isWhite);
        if (active == null) return;

        // find or create AssignedSkillsDTO for this pieceID
        var entry = active.assignedPerPiece.Find(e => e.pieceID == piece.pieceID);
        if (entry == null)
        {
            entry = new AssignedSkillsDTO { pieceID = piece.pieceID };
            active.assignedPerPiece.Add(entry);
        }

        if (isUltimate)
        {
            entry.ultimateSkillID = skill != null ? skill.skillID : null;
        }
        else
        {
            // ensure list length
            while (entry.skills.Count <= slotIndex) entry.skills.Add(null);
            entry.skills[slotIndex] = skill != null ? skill.skillID : null;
        }

        // persist DTO
        SavePresetDto(active, isWhite);

        SyncRuntimeAssignedFromActivePreset(isWhite);

        // --- SYNC RUNTIME MAP IMMEDIATELY (fix race/overwrite issues) ---
        var runtimeDict = isWhite ? assignedSkillsWhite : assignedSkillsBlack;

        // Ensure dictionary contains an entry for this pieceType
        if (!runtimeDict.TryGetValue(pieceType, out var runtimeList))
        {
            runtimeList = new List<SkillSO>();
            // initialize with nulls to activeSlotsCount length
            for (int i = 0; i < activeSlotsCount; i++) runtimeList.Add(null);
            runtimeDict[pieceType] = runtimeList;
        }
        else
        {
            // ensure length
            while (runtimeList.Count < activeSlotsCount) runtimeList.Add(null);
            if (runtimeList.Count > activeSlotsCount)
            {
                runtimeList = runtimeList.GetRange(0, activeSlotsCount);
                runtimeDict[pieceType] = runtimeList;
            }
        }

        if (!isUltimate)
        {
            // set/clear the slot
            runtimeList[slotIndex] = skill;
        }
        else
        {
            // If you want ultimate cached in a runtime map as well, you can add a dedicated map.
            // For now, ultimates continue to be read from DTO via GetAssignedUltimateFor(...)
        }
        // --- end sync ---

        if (isUltimate)
        {
            // sync runtime ultimate cache immediately so UI sees change right away
            var ultDict = isWhite ? assignedUltimateWhite : assignedUltimateBlack;
            if (!ultDict.ContainsKey(pieceType)) ultDict[pieceType] = null;
            ultDict[pieceType] = skill; // skill may be null -> means cleared

            //Debug.Log($"[DeckManager] runtime ultimate cache updated for {pieceType}: {(skill == null ?\"null\":skill.skillID)}");
        }
        
        // fire change event to update UI
                OnDeckChanged?.Invoke(isWhite);
    }

    /// <summary>
    /// Convenience overloads for older calls
    /// </summary>
    public void AssignSkillToPiece(PieceType pieceType, SkillSO skill, bool isWhite)
    {
        AssignSkillToPiece(pieceType, 0, false, skill, isWhite);
    }

    /// <summary>
    /// Get assigned regular skills (as SkillSO) for a pieceType in the active preset.
    /// </summary>
    public List<SkillSO> GetAssignedSkillsFor(PieceType piece, bool isWhite)
    {
        var dict = isWhite ? assignedSkillsWhite : assignedSkillsBlack;
        if (!dict.TryGetValue(piece, out var list))
        {
            // возвращаем новую заполненную null
            var empty = new List<SkillSO>();
            for (int i = 0; i < activeSlotsCount; i++) empty.Add(null);
            return empty;
        }
        // Гарантируем длину:
        if (list.Count < activeSlotsCount)
        {
            for (int i = list.Count; i < activeSlotsCount; i++) list.Add(null);
        }
        else if (list.Count > activeSlotsCount)
        {
            list = list.GetRange(0, activeSlotsCount);
            dict[piece] = list;
        }
        return new List<SkillSO>(list); // возвращаем копию для безопасности
    }

    /// <summary>
    /// Возвращает true, если в активном PresetDTO (для указанной команды) есть запись AssignedSkillsDTO для данного pieceType.
    /// Это позволяет отличить "нет записи" (тогда использовать дефолт из SO) от "запись есть, но поле ultimateSkillID == null" (пользователь явно очистил ульту).
    /// </summary>
    public bool HasAssignedEntryFor(PieceType pieceType, bool isWhite)
    {
        var piece = GetPieceData(pieceType, isWhite);
        if (piece == null) return false;

        var active = GetActivePresetDto(isWhite);
        if (active == null) return false;

        return active.assignedPerPiece.Exists(e => e.pieceID == piece.pieceID);
    }

    /// <summary>
    /// Get assigned ultimate skill for pieceType (or null)
    /// </summary>
    public SkillSO GetAssignedUltimateFor(PieceType pieceType, bool isWhite)
    {
        // check runtime cache first
        var ultDict = isWhite ? assignedUltimateWhite : assignedUltimateBlack;
        if (ultDict.TryGetValue(pieceType, out var so))
            return so;

        // fallback: try reading from DTO and resolving by ID (existing behaviour)
        var piece = GetPieceData(pieceType, isWhite);
        if (piece == null) return null;
        var active = GetActivePresetDto(isWhite);
        if (active == null) return null;
        var entry = active.assignedPerPiece.Find(e => e.pieceID == piece.pieceID);
        if (entry == null) return null;
        var resolved = SkillDatabase.GetSkillByID(entry.ultimateSkillID);
        // also populate runtime cache for next time
        ultDict[pieceType] = resolved;
        return resolved;
    }

    public (List<SkillSO> activeSkills, SkillSO ultimate) GetAssignedSkillsForBattle(PieceType pieceType, bool isWhite)
    {
        var actives = GetAssignedSkillsFor(pieceType, isWhite);
        // гарантируем не больше 3
        if (actives.Count > 3) actives = actives.GetRange(0, 3);
        var ult = GetAssignedUltimateFor(pieceType, isWhite);
        return (actives, ult);
    }

    /// <summary>
    /// Синхронизирует runtime-словарь assignedSkillsWhite/Black с данными активного PresetDTO.
    /// Вызывает SkillDatabase.GetSkillByID для получения SkillSO по сохранённому skillID.
    /// (Не трогает ультимейты — они по-прежнему читаются из DTO через GetAssignedUltimateFor).
    /// </summary>
    private void SyncRuntimeAssignedFromActivePreset(bool isWhite)
    {
        var dict = isWhite ? assignedSkillsWhite : assignedSkillsBlack;
        dict.Clear();

        var active = GetActivePresetDto(isWhite);
        if (active == null) return;

        // Для каждого AssignedSkillsDTO в активном пресете:
        foreach (var entry in active.assignedPerPiece)
        {
            if (entry == null) continue;

            // Найдём соответствующий PieceType по pieceID (поиск перебором всех типов)
            PieceType? foundType = null;
            foreach (PieceType t in System.Enum.GetValues(typeof(PieceType)))
            {
                var pd = GetPieceData(t, isWhite);
                if (pd != null && pd.pieceID == entry.pieceID)
                {
                    foundType = t;
                    break;
                }
            }
            if (foundType == null) continue;

            var list = new List<SkillSO>();
            // Наполняем list до activeSlotsCount элементами (skillSO или null)
            for (int i = 0; i < activeSlotsCount; i++)
            {
                string sid = (i < entry.skills.Count) ? entry.skills[i] : null;
                var s = !string.IsNullOrEmpty(sid) ? SkillDatabase.GetSkillByID(sid) : null;
                list.Add(s);
            }

            dict[foundType.Value] = list;

            // also sync ultimate cache for this piece type
            var ultDict = isWhite ? assignedUltimateWhite : assignedUltimateBlack;
            string ultID = entry.ultimateSkillID;
            SkillSO ultSO = !string.IsNullOrEmpty(ultID) ? SkillDatabase.GetSkillByID(ultID) : null;
            ultDict[foundType.Value] = ultSO;
        }
    }

    // Optionally: helper to load all presetDTOs from PlayerPrefs on startup
    private void LoadAllPresetDTOsFromPrefs()
    {
        EnsurePresetDataInitialized(true);
        EnsurePresetDataInitialized(false);
        for (int i = 0; i < 4; i++)
        {
            var w = LoadPresetDtoFromPrefs(i, true);
            if (w != null) { w.presetIndex = i; whitePresetData[i] = w; }
            var b = LoadPresetDtoFromPrefs(i, false);
            if (b != null) { b.presetIndex = i; blackPresetData[i] = b; }
        }

        // После загрузки всех DTO — синхронизируем runtime для активных пресетов
        //SyncRuntimeAssignedFromActivePreset(true);
        //SyncRuntimeAssignedFromActivePreset(false);
    }
}