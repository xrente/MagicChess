using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PieceComponent : MonoBehaviour
{
    // === Общие данные ===
    public int team;
    public Vector2Int boardPosition;
    public bool hasMoved = false;
    public bool IsAlive => GetCurrentHealth() > 0;
    
    [Header("Runtime")]
    public int activeSkillSlotsCount = 3;
    private bool skillsInitialized = false;

    // === Ссылки на данные и визуал ===
    [Header("Характеристики (SO)")]
    public PieceDataSO data;

    [Header("Материалы")]
    public Material whiteMaterial;
    public Material blackMaterial;

    private Renderer[] renderers;

    public HealthBar healthBarInstance;
    [SerializeField] private HealthBar healthBarPrefab; // назначь префаб в инспекторе
    [SerializeField] private Vector3 healthBarOffset = new Vector3(0, 0, 0); // регулируй высоту

    [Header("Visuals & Attack")]
    public AttackProfile attackProfile;     // назначить в инспекторе конкретный профиль
    public AttackAnimator attackAnimator;   // ссылка на компонент AttackAnimator (на Visuals)
    [HideInInspector] public RuntimeAnimatorController baseController;

    // === Основные компоненты ===
    public StatHandler Stats { get; private set; }
    public BuffHandler Buffs { get; private set; }
    public SkillHandler Skills { get; private set; }
    public UltimateHandler Ultimates { get; private set; }

    // Корутинные поля для безопасной инициализации скиллов из DeckManager
    private Coroutine deckWaitCoroutine = null;
    // Сколько секунд ждать DeckManager.IsInitialized перед отказом (защита от вечного ожидания)
    private const float DECK_WAIT_TIMEOUT = 5f;

    // === Геттеры для UI и логики ===
    public int GetCurrentHealth() => Stats.GetCurrentHealth();
    public int GetMaxHealth() => Stats.GetMaxHealth();
    public int GetCurrentMana() => Stats.GetCurrentMana();
    public int GetMaxMana() => Stats.GetMaxMana();
    public int GetDamage() => data.stats.damage + (Buffs?.GetTotalBonus().bonusDamage ?? 0);
    public int GetPhysicalResistance()
    {
        int baseVal = data?.stats != null ? data.stats.physicalResistance : 0;
        int bonus = Buffs != null ? Buffs.GetTotalBonus().bonusPhysicalRes : 0;
        return baseVal + bonus;
    }

    public int GetMagicResistance()
    {
        int baseVal = data?.stats != null ? data.stats.magicResistance : 0;
        int bonus = Buffs != null ? Buffs.GetTotalBonus().bonusMagicRes : 0;
        return baseVal + bonus;
    }
    public int GetMoveCost() => data.stats.moveCost;
    public int GetAttackCost() => data.stats.attackCost;
    // Геттер типа атаки для базовых атак
    public AttackType GetAttackType()
    {
        return data?.stats != null ? data.stats.attackType : AttackType.Physical;
    }

    void Awake()
    {
        Stats = GetComponent<StatHandler>();
        Stats.Init(this, data.stats);

        Buffs = new BuffHandler(this);

        // Сохраняем оригинальный контроллер (если есть)
        if (attackAnimator != null && attackAnimator.animator != null)
        {
            baseController = attackAnimator.animator.runtimeAnimatorController;
        }

        // если у attackProfile задан override controller — применим его к Animator (если ты используешь override)
        if (attackProfile != null && attackProfile.overrideController != null && attackAnimator != null && attackAnimator.animator != null)
        {
            attackAnimator.animator.runtimeAnimatorController = attackProfile.overrideController;
        }

        // Получаем компонент, но НЕ инициализируем его здесь из possibleSkills
        Skills = GetComponent<SkillHandler>();
        Ultimates = GetComponent<UltimateHandler>();
        InitHealthBar();
    }

    public void TakeDamage(int amount)
    {
        // для совместимости — старый метод оставляем: физический тип с учётом баффовой брони
        TakeDamageOfType(amount, GetAttackType());
    }

    // Новый: универсальный вызов с указанием типа
    public void TakeDamageOfType(int amount, AttackType type)
    {
        int prevHP = GetCurrentHealth();

        // Новый: statHandler сам обратится к Buffs и поглотит броню, поэтому просто передаём тип/кол-во
        Stats.TakeDamageByType(amount, type);

        if (GetCurrentHealth() < prevHP)
        {
            // Показываем урон над якорем — теперь передаём тип, чтобы цвет был корректным
            int delta = prevHP - GetCurrentHealth();
            //FloatingCombatTextManager.Instance?.ShowDamage(transform.position, delta, type);
            FloatingCombatTextManager2.Instance?.ShowDamage(transform, delta, type);

            Ultimates?.AddChargeFromBeingHit();
        }
    }

    public void TakePureDamage(int amount)
    {
        int prevHP = GetCurrentHealth();
        Stats.TakePureDamage(amount);

        if (GetCurrentHealth() < prevHP)
        {
            int delta = prevHP - GetCurrentHealth();
            //FloatingCombatTextManager.Instance?.ShowDamage(transform.position, delta, AttackType.Pure);
            FloatingCombatTextManager2.Instance?.ShowDamage(transform, delta, AttackType.Pure);

            Ultimates?.AddChargeFromBeingHit();
        }
    }

    public void Heal(int amount)
    {
        int prevHP = GetCurrentHealth();
        Stats.Heal(amount);

        if (GetCurrentHealth() > prevHP)
        {
            // Показываем хил над якорем
            //FloatingCombatTextManager.Instance?.ShowHeal(transform.position, GetCurrentHealth() - prevHP);
            FloatingCombatTextManager2.Instance?.ShowHeal(transform, GetCurrentHealth() - prevHP);
        }
    }


    public void ApplyBuff(BuffData buff)
    {
        Buffs.AddBuff(buff, transform.position);
    }

    public void SpendMana(int amount)
    {
        Stats.SpendMana(amount);
    }

    public void RestoreMana(int amount)
    {
        Stats.RestoreMana(amount);
    }

    public void Die()
    {
        LoggerManager.Instance.LogAttack($"{gameObject.name} погиб!");

        if (this is KingComponent)
        {
            Debug.Log("Это был король! Завершаем игру.");
            GameManager.Instance.EndGame(team); // проигравшая команда
        }

        // Удаление с поля
        TileComponent tile = BoardManager.Instance.FindTileByPosition(boardPosition);
        if (tile != null && tile.currentPiece == gameObject)
            tile.currentPiece = null;

        // Убираем из UI
        if (this == PieceMover_NewInput.Instance?.LastTargetedEnemy)
            PieceMover_NewInput.Instance.ClearEnemySelection();
        PieceMover_NewInput.Instance?.RefreshSelectionHighlights();

        if (healthBarInstance != null)
        {
            Destroy(healthBarInstance.gameObject);
        }

        // Убираем из списка фигур команды
        TurnManager.Instance.RemoveUnit(this);

        // Уничтожаем объект
        Destroy(gameObject);
    }

    public Vector2Int GetBoardPosition()
    {
        int x = Mathf.FloorToInt(transform.position.x);
        int z = Mathf.FloorToInt(transform.position.z);
        return new Vector2Int(x, z);
    }


    public void SetPosition(Vector3 worldPos, float tileSize)
    {
        transform.position = worldPos;
        boardPosition = new Vector2Int(Mathf.FloorToInt(worldPos.x / tileSize), Mathf.FloorToInt(worldPos.z / tileSize));
    }

    public void TryUseSkill(int index, Vector2Int target)
    {
        Skills.TryUse(index, target, BoardManager.Instance.board);

        var lastEnemy = PieceMover_NewInput.Instance.LastTargetedEnemy;
        if (lastEnemy != null && lastEnemy.IsAlive)
        {
            EnemyInfoPanel.Instance.Refresh();
        }
    }

    public void TryUseUltimate(Vector2Int target)
    {
        Ultimates.TryUse(target, BoardManager.Instance.board);

        // Обновляем панель врага, если он ещё есть и жив
        var lastEnemy = PieceMover_NewInput.Instance.LastTargetedEnemy;
        if (lastEnemy != null && lastEnemy.IsAlive)
        {
            EnemyInfoPanel.Instance.Refresh();
        }
    }

    public void TickCooldown()
    {
        Skills.TickCooldowns();
        Buffs.TickAllBuffs();
        Ultimates?.AddChargeFromTurnEnd();
    }

    public List<GameObject> GetAvailableTiles(Vector2Int pos, TileComponent[,] board)
    {
        return data.movementPattern != null
            ? data.movementPattern.GetAvailableTiles(pos, board, this)
            : new List<GameObject>();
    }

    public void SetTeam(int team)
    {
        this.team = team;

        // Поворот
        if (team == 1)
            transform.rotation = Quaternion.Euler(0, 180f, 0f);

        // Заменяем материалы на всех дочерних рендерах
        if (renderers == null || renderers.Length == 0)
            renderers = GetComponentsInChildren<Renderer>();

        Material matToApply = team == 0 ? whiteMaterial : blackMaterial;

        foreach (Renderer rend in renderers)
        {
            rend.material = matToApply;
        }

        // Инициализация скиллов: делаем это немедленно, если DeckManager уже готов,
        // иначе — запустим корутину, которая подождёт и вызовет InitializeSkillsFromDeck()
        if (deckWaitCoroutine != null)
        {
            StopCoroutine(deckWaitCoroutine);
            deckWaitCoroutine = null;
        }

        if (DeckManager.Instance != null && DeckManager.Instance.IsInitialized)
        {
            InitializeSkillsFromDeck();
        }
        else
        {
            deckWaitCoroutine = StartCoroutine(EnsureSkillsLoadedFromDeck());
        }
    }

    public void SetData(PieceDataSO pieceData)
    {
        data = pieceData;
    }

    public string GetDisplayName()
    {
        string teamPrefix = team == 0 ? "White" : "Black";

        if (data == null || string.IsNullOrEmpty(data.pieceName))
            return $"{teamPrefix} Unit";

        string[] parts = data.pieceName.Split('_');
        string baseName = parts.Length > 0 ? parts[0] : data.pieceName;

        return $"{teamPrefix} {baseName}";
    }

    public int GetSkillCooldown(int index)
    {
        return Skills.GetSkillCooldown(index);
    }

    public void InitHealthBar()
    {
        if (healthBarPrefab != null)
        {
            var hb = Instantiate(healthBarPrefab, transform.position, Quaternion.identity);
            hb.transform.SetParent(null); // в World Space
            hb.AttachTo(transform, healthBarOffset); // метод в HealthBar, чтобы следил за позицией

            // Сохраняем ссылку
            healthBarInstance = hb;

            // Подписываемся на событие изменения здоровья
            Stats.OnHealthChanged -= OnStatsHealthChanged; // защита от двойной подписки
            Stats.OnHealthChanged += OnStatsHealthChanged;

            // Инициализация значений
            hb.SetMaxHP(GetMaxHealth());
            hb.SetHP(GetCurrentHealth(), GetMaxHealth());

            // По умолчанию скрыта
            hb.Hide();
        }
    }

    public void CreateHealthBar()
    {
        if (healthBarPrefab != null && healthBarInstance == null)
        {
            healthBarInstance = Instantiate(healthBarPrefab, Vector3.zero, Quaternion.identity);
            healthBarInstance.Init(transform);
            healthBarInstance.gameObject.SetActive(false); // По умолчанию скрыт
        }
    }

    public void ShowHealthBar(bool show)
    {
        if (healthBarInstance != null)
            healthBarInstance.gameObject.SetActive(show);
    }

    public void UpdateHealthBar()
    {
        if (healthBarInstance != null)
        {
            var totals = Buffs != null ? Buffs.GetTotalBonus() : new BuffHandler.BuffStats();
            // SetHP(current, max, physCur, physMax, magCur, magMax)
            healthBarInstance.SetHP(GetCurrentHealth(), Stats.GetMaxHealth(),
                totals.physicalArmor, totals.physicalArmorMax,
                totals.magicalArmor, totals.magicalArmorMax);
        }
    }

    private void OnStatsHealthChanged(int currentHP, int maxHP)
    {
        // Получаем текущие пулы брони и их макс значения из BuffHandler
        var totals = Buffs != null ? Buffs.GetTotalBonus() : new BuffHandler.BuffStats();

        // Передаём всё в HealthBar.SetHP (новая сигнатура)
        if (healthBarInstance != null)
        {
            healthBarInstance.SetHP(
                currentHP,
                maxHP,
                totals.physicalArmor, totals.physicalArmorMax,
                totals.magicalArmor, totals.magicalArmorMax
            );
        }
    }

    public void InitializeSkillsFromDeck()
    {
        if (skillsInitialized) return;
        skillsInitialized = true;

        List<SkillSO> skillsToLoad = null;
        var dm = DeckManager.Instance;

        if (dm != null && data != null)
        {
            // Берём назначённые скиллы (если есть)
            var assigned = dm.GetAssignedSkillsFor(data.pieceType, (team == 0));
            // Если есть непустой список назначений — используем его как исходный (включая null'ы)
            if (assigned != null && assigned.Count > 0)
            {
                skillsToLoad = new List<SkillSO>(assigned);
            }
        }

        if (skillsToLoad == null)
        {
            // Если явных назначений нет — создаём список пустых слотов (не подставляем possibleSkills)
            skillsToLoad = new List<SkillSO>();
            for (int i = 0; i < activeSkillSlotsCount; i++) skillsToLoad.Add(null);
        }

        if (Skills == null) Skills = GetComponent<SkillHandler>();
        Skills.Init(this, skillsToLoad);

        // Получаем ульту через единую точку — метод уважает "явно очищенные" слоты в DeckManager
        SkillSO ultToLoad = GetAssignedUltimateSkill(); // теперь возвращает null если не назначено

        if (ultToLoad != null)
        {
            if (Ultimates == null) Ultimates = GetComponent<UltimateHandler>();
            Ultimates.Init(this, ultToLoad);
        }
        else
        {
            // не инициализируем ульту — у юнита её нет в рантайме
            Ultimates = null;
        }
    }

    private IEnumerator EnsureSkillsLoadedFromDeck()
    {
        float elapsed = 0f;

        // Ждём появления DeckManager и его готовности (IsInitialized == true)
        while ((DeckManager.Instance == null || !DeckManager.Instance.IsInitialized) && elapsed < DECK_WAIT_TIMEOUT)
        {
            elapsed += Time.deltaTime;
            yield return null;
        }

        // Попытка инициализации скиллов (InitializeSkillsFromDeck защищена флагом skillsInitialized)
        InitializeSkillsFromDeck();

        deckWaitCoroutine = null;
    }

    /// <summary>
    /// Возвращает ульту, которая должна быть использована в рантайме:
    /// - Если DeckManager явно назначил ульту (или явно очистил слот) и DeckManager поддерживает HasAssignedEntryFor(), - используем его результат (может быть null).
    /// - Иначе, если DeckManager возвращает назначенную ульту (без метода HasAssignedEntryFor) — используем её, если не null.
    /// - В противном случае — fallback на data.GetDefaultUltimate().
    /// </summary>
    // PieceComponent.cs
    public SkillSO GetAssignedUltimateSkill()
    {
        if (data == null) return null;

        var dm = DeckManager.Instance;
        if (dm != null)
        {
            // Если в DeckManager есть явная запись для этого типа (в пресете) — уважить её (может быть null)
            if (dm.HasAssignedEntryFor(data.pieceType, (team == 0)))
            {
                return dm.GetAssignedUltimateFor(data.pieceType, (team == 0)); // может вернуть null — это нормально
            }
        }

        // НЕТ fallback'а на data.GetDefaultUltimate() — возвращаем null, значит ульты в бою нет
        return null;
    }

    private void OnDestroy()
    {
        if (Stats != null) Stats.OnHealthChanged -= OnStatsHealthChanged;

        if (deckWaitCoroutine != null)
        {
            StopCoroutine(deckWaitCoroutine);
            deckWaitCoroutine = null;
        }
    }

    public void StartAttack(GameObject target)
    {
        if (attackAnimator == null)
        {
            // для совместимости: fallback — применяем хит сразу
            ApplyHitToTarget(target);
            return;
        }

        Vector3 targetPos = target.transform.position + Vector3.up * attackAnimator.tileYOffset;

        // передаём профиль в PlayAttack
        attackAnimator.FaceTarget(targetPos, instant: false);
        attackAnimator.PlayAttack(target, ApplyHitToTarget, attackProfile, this.gameObject);
    }

    // Этот метод применяет урон к цели — передаётся как callback
    private void ApplyHitToTarget(GameObject target)
    {
        if (target == null) return;
        var targetPc = target.GetComponent<PieceComponent>();
        if (targetPc == null) return;

        int dmg = GetDamage();
        AttackType type = GetAttackType();
        targetPc.TakeDamageOfType(dmg, type);
    }
}
