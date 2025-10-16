using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Простой менеджер ИИ для команды aiTeam (по умолчанию 1 — чёрные).
/// Поведение:
///  - для каждой живой фигуры команды ищет ближайшую вражескую фигуру;
///  - если цель в зоне атаки (использует piece.data.attackPattern.GetAttackableTiles) — атакует;
///  - иначе делает один шаг навстречу (по X или Y), если есть стамина;
///  - по завершении всех действий вызывает TurnManager.EndTurn().
///
/// Этот класс не эмулирует клики — он вызывает методы логики напрямую.
/// </summary>
public class AIManager : MonoBehaviour
{
    [Tooltip("ID команды которую управляет ИИ (по умолчанию 1 = черные)")]
    public int aiTeam = 1;

    [Tooltip("Задержка между действиями отдельных юнитов (сек). Ставьте 0 для мгновенной игры.")]
    public float actionDelay = 0.35f;

    [Header("AI Heuristic Weights (tune in Inspector)")]
    [Tooltip("Базовый вес за каждого попавшего врага")]
    public int weightEnemies = 18;
    [Tooltip("Бонус за добивание (килл)")]
    public int weightKills = 160;
    [Tooltip("Вес за суммарную ценность целей (king > others)")]
    public int weightValue = 8;
    [Tooltip("Штраф за попадание по союзникам")]
    public int weightAlliesPenalty = 140;
    [Tooltip("Штраф за количество врагов рядом (реталиация)")]
    public int weightRetaliation = 28;
    [Tooltip("Штраф если сам кастер с низким HP")]
    public int weightLowHpPenalty = 220;
    [Tooltip("Бонус если это ульта")]
    public int weightUltimateBonus = 90;

    private bool busy = false;

    private bool subscribedToTurnManager = false;
    private Coroutine waitForTMCoroutine = null;

    private void OnEnable()
    {
        TrySubscribeToTurnManager();
    }

    private void OnDisable()
    {
        TryUnsubscribeFromTurnManager();
        if (waitForTMCoroutine != null)
        {
            StopCoroutine(waitForTMCoroutine);
            waitForTMCoroutine = null;
        }
    }

    private void Start()
    {
        // На случай, если OnEnable был вызван до того, как TurnManager создался.
        TrySubscribeToTurnManager();
    }

    private void TrySubscribeToTurnManager()
    {
        if (subscribedToTurnManager) return;

        if (TurnManager.Instance != null)
        {
            TurnManager.Instance.OnTurnChanged.AddListener(OnTurnChanged);
            subscribedToTurnManager = true;
            // Debug.Log("AIManager: подписался на TurnManager.OnTurnChanged");
        }
        else
        {
            // Подписка ещё не готова — ждём появления TurnManager.Instance
            if (waitForTMCoroutine == null)
                waitForTMCoroutine = StartCoroutine(WaitForTurnManagerAndSubscribe());
        }
    }

    private IEnumerator WaitForTurnManagerAndSubscribe()
    {
        // подождём до 5 сек максимум, чтобы не вешать вечный цикл
        float timeout = 5f;
        float t = 0f;
        while (TurnManager.Instance == null && t < timeout)
        {
            t += Time.deltaTime;
            yield return null;
        }

        waitForTMCoroutine = null;
        if (TurnManager.Instance != null && !subscribedToTurnManager)
        {
            TurnManager.Instance.OnTurnChanged.AddListener(OnTurnChanged);
            subscribedToTurnManager = true;
            // Debug.Log("AIManager: подписался (после ожидания) на TurnManager.OnTurnChanged");
        }
    }

    private void TryUnsubscribeFromTurnManager()
    {
        if (!subscribedToTurnManager) return;
        if (TurnManager.Instance != null)
        {
            TurnManager.Instance.OnTurnChanged.RemoveListener(OnTurnChanged);
        }
        subscribedToTurnManager = false;
    }

    private void OnTurnChanged(bool isWhiteTurn)
    {
        // TurnManager передаёт true если ход белых; если ход команды AI (aiTeam) — запускаем
        bool aiShouldMove = (TurnManager.Instance != null && TurnManager.Instance.currentTeam == aiTeam);
        if (aiShouldMove && !busy)
        {
            StartCoroutine(RunAITurn());
        }
    }

    private IEnumerator RunAITurn()
    {
        busy = true;

        // Копируем список, т.к. во время хода объекты могут умирать
        var teamPieces = BoardManager.Instance.GetAllPiecesForTeam(aiTeam)
            .Select(go => go.GetComponent<PieceComponent>())
            .Where(pc => pc != null && pc.IsAlive)
            .ToList();

        // Если нет фигур — сразу заканчиваем ход
        if (teamPieces.Count == 0)
        {
            TurnManager.Instance.EndTurn();
            busy = false;
            yield break;
        }

        foreach (var pc in teamPieces)
        {
            // пропускаем если умерли или уже потратили возможность (hasMoved)
            if (pc == null || !pc.IsAlive) continue;

            // Если Turn changed during coroutine (edge cases), проверяем команда всё ещё AI
            if (TurnManager.Instance.currentTeam != aiTeam) break;

            // Найдём ближайшую вражескую фигуру
            var enemies = BoardManager.Instance.GetAllPiecesForTeam(1 - aiTeam)
                .Select(go => go.GetComponent<PieceComponent>())
                .Where(e => e != null && e.IsAlive)
                .ToList();

            if (enemies.Count == 0)
            {
                // Нечего атаковать — заканчиваем
                break;
            }

            PieceComponent nearest = FindNearest(pc, enemies);
            if (nearest == null) continue;

            // кеш attackable tiles для текущего pc — используем при генерации кандидатов
            HashSet<Vector2Int> attackableSetForPc = null;
            if (pc != null && pc.data != null && pc.data.attackPattern != null)
            {
                var atkTilesGO = pc.data.attackPattern.GetAttackableTiles(pc.boardPosition, BoardManager.Instance.board, pc.team, true);
                if (atkTilesGO != null)
                {
                    attackableSetForPc = new HashSet<Vector2Int>(
                        atkTilesGO
                            .Where(go => go != null)
                            .Select(go => go.GetComponent<TileComponent>())
                            .Where(tc => tc != null)
                            .Select(tc => tc.boardPosition)
                    );
                }
            }

            // --- NEW: генерация кандидатов с проверкой валидных каст-позиций и поддержкой ульт ---
            var board = BoardManager.Instance.board;
            var allSkills = pc.Skills?.GetAllSkills(); // адаптируй имя метода, если у тебя другое
            if (allSkills != null && allSkills.Count > 0)
            {
                var candidates = new List<(SkillSO skill, Vector2Int castPos, int priority, bool offensive)>();

                // предвычислим границы поиска каст-позиций для производительности
                int boardW = board.GetLength(0);
                int boardH = board.GetLength(1);

                // радиус поиска (если в SkillSO есть maxRange — используй его); иначе используем дефолт (размер доски)
                int defaultSearchRadius = Mathf.Max(boardW, boardH); // для 8x8 => 8

                // получим список целей
                var enemiesList = enemies; // как раньше
                var alliesList = BoardManager.Instance.GetAllPiecesForTeam(pc.team)
                                .Select(go => go.GetComponent<PieceComponent>())
                                .Where(a => a != null && a.IsAlive).ToList();

                // --- Обработка Ульты отдельно (если есть) ---
                if (pc.Ultimates != null)
                {
                    var ultSkill = pc.Ultimates.GetUltimateSkill();
                    if (ultSkill != null && ultSkill.allowAI && pc.Ultimates.CanUse())
                    {
                        var visitedCast = new HashSet<Vector2Int>();
                        int basePriority = ultSkill.aiPriority + (ultSkill.isUltimate ? 200 : 0);
                        var boardLocal = board; // предполагается, что board объявлен выше

                        // радиус для ульты (если у ульты есть ограничение — используем его, иначе default)
                        int ultRadius = defaultSearchRadius;
                        if (ultSkill.HasMaxRange()) ultRadius = Mathf.Min(ultRadius, ultSkill.GetMaxRange());

                        // Offensive pass (по врагам)
                        foreach (var enemy in enemies)
                        {
                            if (enemy == null) continue;
                            var possible = GetCandidateCastPositionsForTarget(ultSkill, pc, enemy.boardPosition, boardLocal, attackableSetForPc);
                            if (possible == null || possible.Count == 0) continue;

                            foreach (var castPos in possible)
                            {
                                // ограничение радиуса от кастера
                                if (Mathf.Abs(castPos.x - pc.boardPosition.x) > ultRadius || Mathf.Abs(castPos.y - pc.boardPosition.y) > ultRadius) continue;

                                if (visitedCast.Contains(castPos)) continue;
                                visitedCast.Add(castPos);

                                // Проверка CanUse/валидности (без списания)
                                // Для ульты мы пока проверяем базовые условия (манна/заряд/кулдаун) через UltimateHandler.CanUse/проверки
                                if (!pc.Ultimates.CanUse()) continue; // на всякий случай

                                var affected = ultSkill.GetAffectedTiles(castPos, boardLocal, pc);
                                if (affected == null || affected.Count == 0) continue;

                                // Подсчёт целей
                                int enemiesHit = 0;
                                int alliesHit = 0;
                                foreach (var t in affected)
                                {
                                    if (t == null || t.currentPiece == null) continue;
                                    var targetPc = t.currentPiece.GetComponent<PieceComponent>();
                                    if (targetPc == null || !targetPc.IsAlive) continue;
                                    if (targetPc.team != pc.team) enemiesHit++;
                                    else alliesHit++;
                                }

                                if (ultSkill.IsDamageOrDebuff())
                                {
                                    if (enemiesHit > 0)
                                    {
                                        int dynPriority = EvaluateCandidate(ultSkill, pc, castPos, affected, basePriority, boardLocal);
                                        candidates.Add((ultSkill, castPos, dynPriority, true));
                                    }
                                }
                                else
                                {
                                    if (alliesHit > 0)
                                    {
                                        int dynPriority = EvaluateCandidate(ultSkill, pc, castPos, affected, basePriority, boardLocal);
                                        candidates.Add((ultSkill, castPos, dynPriority, false));
                                    }
                                }
                            }
                        }

                        // Support pass (по союзникам)
                        foreach (var ally in alliesList)
                        {
                            if (ally == null) continue;
                            var possible = GetCandidateCastPositionsForTarget(ultSkill, pc, ally.boardPosition, boardLocal, attackableSetForPc);
                            if (possible == null || possible.Count == 0) continue;

                            foreach (var castPos in possible)
                            {
                                if (Mathf.Abs(castPos.x - pc.boardPosition.x) > ultRadius || Mathf.Abs(castPos.y - pc.boardPosition.y) > ultRadius) continue;

                                if (visitedCast.Contains(castPos)) continue;
                                visitedCast.Add(castPos);

                                if (!pc.Ultimates.CanUse()) continue;

                                var affected = ultSkill.GetAffectedTiles(castPos, boardLocal, pc);
                                if (affected == null || affected.Count == 0) continue;

                                int enemiesHit = 0;
                                int alliesHit = 0;
                                foreach (var t in affected)
                                {
                                    if (t == null || t.currentPiece == null) continue;
                                    var targetPc = t.currentPiece.GetComponent<PieceComponent>();
                                    if (targetPc == null || !targetPc.IsAlive) continue;
                                    if (targetPc.team != pc.team) enemiesHit++;
                                    else alliesHit++;
                                }

                                if (!ultSkill.IsDamageOrDebuff())
                                {
                                    if (alliesHit > 0)
                                    {
                                        int dynPriority = EvaluateCandidate(ultSkill, pc, castPos, affected, basePriority, boardLocal);
                                        candidates.Add((ultSkill, castPos, dynPriority, false));
                                    }
                                }
                            }
                        }
                    }
                }

                // --- Обработка обычных скиллов ---
                for (int si = 0; si < allSkills.Count; si++)
                {
                    var skill = allSkills[si];
                    if (skill == null) continue;
                    if (!skill.allowAI) continue;

                    // Если ульта и нет заряда — пропускаем. Если ульта и готова — даём бонус к приоритету.
                    int basePriority = skill.aiPriority;
                    if (skill.isUltimate)
                    {
                        bool ultReady = (pc.Ultimates != null && pc.Ultimates.CanUse());
                        if (!ultReady) continue;
                        basePriority += 200;
                    }

                    Vector2Int center = pc.boardPosition;
                    int radius = defaultSearchRadius;
                    if (skill.HasMaxRange()) radius = Mathf.Min(radius, skill.GetMaxRange());

                    var visitedCast = new HashSet<Vector2Int>();

                    // 1) Offensive pass: для каждого врага генерируем candidate cast positions
                    foreach (var enemy in enemiesList)
                    {
                        if (enemy == null) continue;
                        var possible = GetCandidateCastPositionsForTarget(skill, pc, enemy.boardPosition, board, attackableSetForPc);
                        if (possible == null || possible.Count == 0) continue;

                        foreach (var castPos in possible)
                        {
                            if (Mathf.Abs(castPos.x - center.x) > radius || Mathf.Abs(castPos.y - center.y) > radius) continue;

                            if (visitedCast.Contains(castPos)) continue;
                            visitedCast.Add(castPos);

                            // Быстрая проверка CanUse (без списания)
                            if (!pc.Skills.CanUse(si, castPos, board)) continue;

                            var affected = skill.GetAffectedTiles(castPos, board, pc);
                            if (affected == null || affected.Count == 0) continue;

                            int enemiesHit = 0;
                            int alliesHit = 0;
                            foreach (var t in affected)
                            {
                                if (t == null || t.currentPiece == null) continue;
                                var targetPc = t.currentPiece.GetComponent<PieceComponent>();
                                if (targetPc == null || !targetPc.IsAlive) continue;
                                if (targetPc.team != pc.team) enemiesHit++;
                                else alliesHit++;
                            }

                            if (skill.IsDamageOrDebuff())
                            {
                                if (enemiesHit > 0)
                                {
                                    int dynPriority = EvaluateCandidate(skill, pc, castPos, affected, basePriority, board);
                                    candidates.Add((skill, castPos, dynPriority, true));
                                }
                            }
                            else
                            {
                                // скилл не оффенсивный и попадает по врагам — обычно не то, пропускаем
                            }
                        }
                    }

                    // 2) Support pass: для баффов/хилов генерируем кандидатов по союзникам
                    foreach (var ally in alliesList)
                    {
                        if (ally == null) continue;
                        var possible = GetCandidateCastPositionsForTarget(skill, pc, ally.boardPosition, board, attackableSetForPc);
                        if (possible == null || possible.Count == 0) continue;

                        foreach (var castPos in possible)
                        {
                            if (Mathf.Abs(castPos.x - center.x) > radius || Mathf.Abs(castPos.y - center.y) > radius) continue;

                            if (visitedCast.Contains(castPos)) continue;
                            visitedCast.Add(castPos);

                            if (!pc.Skills.CanUse(si, castPos, board)) continue;

                            var affected = skill.GetAffectedTiles(castPos, board, pc);
                            if (affected == null || affected.Count == 0) continue;

                            int enemiesHit = 0;
                            int alliesHit = 0;
                            foreach (var t in affected)
                            {
                                if (t == null || t.currentPiece == null) continue;
                                var targetPc = t.currentPiece.GetComponent<PieceComponent>();
                                if (targetPc == null || !targetPc.IsAlive) continue;
                                if (targetPc.team != pc.team) enemiesHit++;
                                else alliesHit++;
                            }

                            if (!skill.IsDamageOrDebuff())
                            {
                                if (alliesHit > 0)
                                {
                                    int dynPriority = EvaluateCandidate(skill, pc, castPos, affected, basePriority, board);
                                    candidates.Add((skill, castPos, dynPriority, false));
                                }
                            }
                        }
                    }
                } // конец for skills

                // сортируем кандидатов по приоритету (desc), оффенсивные первыми при равенстве
                var ordered = candidates
                    .OrderByDescending(c => c.priority)
                    .ThenByDescending(c => c.offensive ? 1 : 0)
                    .ToList();

                // пробуем применить кандидата: используем CanUse+TryUse
                foreach (var cand in ordered)
                {
                    if (cand.skill.isUltimate)
                    {
                        // ульта: используем UltimateHandler
                        if (pc.Ultimates == null) continue;
                        if (!pc.Ultimates.CanUse()) continue;

                        bool usedUlt = pc.Ultimates.TryUse(cand.castPos, board);
                        if (usedUlt)
                        {
                            pc.hasMoved = true;
                            if (actionDelay > 0f) yield return new WaitForSeconds(actionDelay);
                            break;
                        }
                    }
                    else
                    {
                        int idx = pc.Skills.GetAllSkills().IndexOf(cand.skill);
                        if (idx < 0) continue;

                        if (!pc.Skills.CanUse(idx, cand.castPos, board)) continue;

                        bool used = pc.Skills.TryUseSkill(cand.skill, cand.castPos, board);
                        if (used)
                        {
                            pc.hasMoved = true;
                            if (actionDelay > 0f) yield return new WaitForSeconds(actionDelay);
                            break;
                        }
                    }
                }
            }
            // --- END skill generation/use ---

            // Сначала проверяем — доступна ли атакуемая клетка для этой фигуры
            bool canAttack = IsTargetInAttackRange(pc, nearest);

            if (canAttack && TurnManager.Instance.HasEnoughStamina(pc.GetAttackCost()))
            {
                // Выполняем атаку (аналог HandleEnemyClick в PieceMover)
                TurnManager.Instance.SpendStamina(pc.GetAttackCost());
                LoggerManager.Instance.LogAttack($"{pc.GetDisplayName()} атакует {nearest.GetDisplayName()} и наносит {pc.GetDamage()} урона.");

                int prevHP = nearest.GetCurrentHealth();
                int damage = pc.GetDamage();
                AttackType atkType = pc.GetAttackType();

                nearest.TakeDamageOfType(damage, atkType);

                // Пополняем заряд ульты, если был реальный урон
                if (nearest.GetCurrentHealth() < prevHP)
                    pc?.Ultimates?.AddChargeFromHit();

                // Обновление UI панели цели (если открыта)
                EnemyInfoPanel.Instance?.Refresh();

                // Подождать небольшую паузу
                if (actionDelay > 0f) yield return new WaitForSeconds(actionDelay);

                // отметим что юнит сделал действие (если у тебя используется hasMoved / другие флаги)
                pc.hasMoved = true;
                continue; // идём к следующему юниту
            }

            // Если не можем атаковать — попытаемся переместиться (с учётом правил движения фигуры)
            if (TurnManager.Instance.HasEnoughStamina(pc.GetMoveCost()))
            {
                // Получаем список легальных тайлов для этой фигуры (movementPattern учитывается внутри)
                var moveObjs = pc.GetAvailableTiles(pc.boardPosition, BoardManager.Instance.board); // List<GameObject>
                TileComponent bestTile = null;
                float bestDist = float.MaxValue;

                // Цель (позиция ближайшего врага)
                Vector2Int targetPos = nearest.boardPosition;

                foreach (var obj in moveObjs)
                {
                    if (obj == null) continue;
                    TileComponent tile = obj.GetComponent<TileComponent>();
                    if (tile == null) continue;

                    // Пропускаем клетки, где стоит другой юнит (если это не сам юнит)
                    if (tile.currentPiece != null && tile.currentPiece != pc.gameObject) continue;

                    // Не рассматриваем текущую клетку
                    if (tile.boardPosition == pc.boardPosition) continue;

                    // Выбираем тайл, который минимизирует расстояние до цели (можно заменить на свою эвристику)
                    float d = Vector2Int.Distance(tile.boardPosition, targetPos);
                    if (d < bestDist)
                    {
                        bestDist = d;
                        bestTile = tile;
                    }
                }

                if (bestTile != null)
                {
                    // Сохраним прежнюю позицию, т.к. SetPosition её изменит
                    Vector2Int prevPos = pc.boardPosition;
                    TileComponent prevTile = BoardManager.Instance.FindTileByPosition(prevPos);

                    // Тратим стамину
                    TurnManager.Instance.SpendStamina(pc.GetMoveCost());

                    // Перемещаем
                    Vector3 targetWorld = bestTile.transform.position;
                    targetWorld.y = pc.transform.position.y;
                    pc.SetPosition(targetWorld, 1.1f);

                    if (prevTile != null && prevTile.currentPiece == pc.gameObject)
                        prevTile.currentPiece = null;

                    bestTile.currentPiece = pc.gameObject;
                    pc.hasMoved = true;

                    if (actionDelay > 0f) yield return new WaitForSeconds(actionDelay);

                    // --- опционально: после перемещения попытаться атаковать, если теперь в зоне ---
                    bool canNowAttack = IsTargetInAttackRange(pc, nearest);
                    if (canNowAttack && TurnManager.Instance.HasEnoughStamina(pc.GetAttackCost()))
                    {
                        TurnManager.Instance.SpendStamina(pc.GetAttackCost());
                        LoggerManager.Instance.LogAttack($"{pc.GetDisplayName()} атакует {nearest.GetDisplayName()} и наносит {pc.GetDamage()} урона.");

                        int prevHP2 = nearest.GetCurrentHealth();
                        int damage2 = pc.GetDamage();
                        AttackType atkType2 = pc.GetAttackType();
                        nearest.TakeDamageOfType(damage2, atkType2);

                        if (nearest.GetCurrentHealth() < prevHP2)
                            pc?.Ultimates?.AddChargeFromHit();

                        if (actionDelay > 0f) yield return new WaitForSeconds(actionDelay);
                    }
                }
                else
                {
                    // Ничего легального для движения не найдено (в т.ч. всё занято) — можно пропустить или попытаться альтернативой
                    // (Можно оставить пусто — юнит пропускает ход)
                }
            }
            // иначе — не хватает стамины => пропускаем юнита
        }

        // По завершении действий ИИ завершает ход
        // Небольшая пауза перед EndTurn чтобы дать UI обновиться
        if (actionDelay > 0f) yield return new WaitForSeconds(0.2f);
        TurnManager.Instance.EndTurn();

        busy = false;
    }

    private PieceComponent FindNearest(PieceComponent from, List<PieceComponent> candidates)
    {
        PieceComponent best = null;
        float bestDist = float.MaxValue;
        Vector2Int posFrom = from.boardPosition;
        foreach (var c in candidates)
        {
            if (c == null || !c.IsAlive) continue;
            float d = Vector2Int.Distance(posFrom, c.boardPosition);
            if (d < bestDist)
            {
                bestDist = d;
                best = c;
            }
        }
        return best;
    }

    private bool IsTargetInAttackRange(PieceComponent pc, PieceComponent target)
    {
        if (pc == null || target == null || pc.data == null) return false;

        var board = PieceMover_NewInput.Instance?.board;
        if (pc.data.attackPattern == null) return false;

        // Используем тот же вызов, что и в PieceMover: получаем список реальных тайлов, которые атака затронет
        var tiles = pc.data.attackPattern.GetAttackableTiles(pc.boardPosition, board, pc.team);
        if (tiles == null || tiles.Count == 0) return false;

        foreach (var t in tiles)
        {
            if (t == null) continue;
            var tc = t.GetComponent<TileComponent>();
            if (tc == null) continue;
            if (tc.boardPosition == target.boardPosition) return true;
        }
        return false;
    }

    /// <summary>
    /// Возвращает следующий шаг (один по координате X или Y), который максимально приближает к цели.
    /// </summary>
    private Vector2Int GetStepTowards(Vector2Int cur, Vector2Int target)
    {
        int dx = target.x - cur.x;
        int dy = target.y - cur.y;

        Vector2Int step = cur;

        // Предпочитаем сокращать большую компоненту
        if (Mathf.Abs(dx) >= Mathf.Abs(dy))
            step.x += (int)Mathf.Sign(dx);
        else
            step.y += (int)Mathf.Sign(dy);

        // Если выход за пределы доски — возвращаем текущее положение
        if (!IsInsideBoard(step)) return cur;
        return step;
    }

    private bool IsInsideBoard(Vector2Int pos)
    {
        var mover = PieceMover_NewInput.Instance;
        if (mover == null || mover.board == null) return false;
        return pos.x >= 0 && pos.x < mover.board.GetLength(0) && pos.y >= 0 && pos.y < mover.board.GetLength(1);
    }

    // В AIManager (помести в класс)
    private bool IsInsideBoard(Vector2Int pos, TileComponent[,] board)
    {
        var mover = PieceMover_NewInput.Instance;
        if (mover == null || mover.board == null) return false;
        return pos.x >= 0 && pos.x < board.GetLength(0) && pos.y >= 0 && pos.y < board.GetLength(1);
    }

    private bool IsPosWithinAttackPattern(PieceComponent user, Vector2Int castPos, TileComponent[,] board, bool includeSelf)
    {
        if (user == null || user.data == null || user.data.attackPattern == null) return true; // если нет паттерна — позволяем
        var atk = user.data.attackPattern.GetAttackableTiles(user.boardPosition, board, user.team, includeSelf);
        if (atk == null || atk.Count == 0) return false;
        foreach (var go in atk)
        {
            if (go == null) continue;
            var tc = go.GetComponent<TileComponent>();
            if (tc == null) continue;
            if (tc.boardPosition == castPos) return true;
        }
        return false;
    }

    /// <summary>
    /// Возвращает набор возможных позиций кастования (castPos) для того, чтобы при касте скилл
    /// попал по цели targetPos. Работает для твоих типов скиллов: AOE, Linear, SingleTarget.
    /// </summary>
    private List<Vector2Int> GetCandidateCastPositionsForTarget(SkillSO skill, PieceComponent user, Vector2Int targetPos, TileComponent[,] board, HashSet<Vector2Int> attackableSet = null)
    {
        var result = new List<Vector2Int>();
        if (skill == null || user == null || board == null) return result;

        bool UseSet() => attackableSet != null;

        int w = board.GetLength(0);
        int h = board.GetLength(1);

        // Локальный helper: проверка позиции с учётом attackableSet (если он есть) или fallback
        bool PositionAllowed(Vector2Int pos)
        {
            if (!IsInsideBoard(pos, board)) return false;
            if (UseSet()) return attackableSet.Contains(pos);
            return IsPosWithinAttackPattern(user, pos, board, skill.canTargetSelf);
        }

        // --- Single-target: просто целевая клетка (учитываем canTargetSelf внутри CanUse) ---
        if (skill is SingleTargetSkillSO || skill is SingleTargetUltimateSkillSO)
        {
            if (PositionAllowed(targetPos))
                result.Add(targetPos);
            return result;
        }

        // --- AOE (центральный + радиальные вдоль 4+-4 диагоналей) ---
        if (skill is AOESkillSO aoe)
        {
            // Добавляем сам центр, если разрешено
            if (PositionAllowed(targetPos))
                result.Add(targetPos);

            Vector2Int[] straightDirs = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };
            Vector2Int[] diagonalDirs = { new Vector2Int(1, 1), new Vector2Int(-1, 1), new Vector2Int(1, -1), new Vector2Int(-1, -1) };

            if (aoe.affectStraight)
            {
                int r = Mathf.Max(0, aoe.straightRadius);
                foreach (var dir in straightDirs)
                {
                    for (int i = 1; i <= r; i++)
                    {
                        var pos = targetPos - dir * i;
                        if (!IsInsideBoard(pos, board)) break;
                        if (!PositionAllowed(pos)) continue;
                        result.Add(pos);
                    }
                }
            }

            if (aoe.affectDiagonal)
            {
                int r = Mathf.Max(0, aoe.diagonalRadius);
                foreach (var dir in diagonalDirs)
                {
                    for (int i = 1; i <= r; i++)
                    {
                        var pos = targetPos - dir * i;
                        if (!IsInsideBoard(pos, board)) break;
                        if (!PositionAllowed(pos)) continue;
                        result.Add(pos);
                    }
                }
            }

            return result.Distinct().ToList();
        }

        // AOEUltimateSkillSO (аналогично)
        if (skill is AOEUltimateSkillSO aoeUlt)
        {
            if (PositionAllowed(targetPos)) result.Add(targetPos);

            Vector2Int[] straightDirs = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };
            Vector2Int[] diagonalDirs = { new Vector2Int(1, 1), new Vector2Int(-1, 1), new Vector2Int(1, -1), new Vector2Int(-1, -1) };

            if (aoeUlt.affectStraight)
            {
                int r = Mathf.Max(0, aoeUlt.straightRadius);
                foreach (var dir in straightDirs)
                {
                    for (int i = 1; i <= r; i++)
                    {
                        var pos = targetPos - dir * i;
                        if (!IsInsideBoard(pos, board)) break;
                        if (!PositionAllowed(pos)) continue;
                        result.Add(pos);
                    }
                }
            }

            if (aoeUlt.affectDiagonal)
            {
                int r = Mathf.Max(0, aoeUlt.diagonalRadius);
                foreach (var dir in diagonalDirs)
                {
                    for (int i = 1; i <= r; i++)
                    {
                        var pos = targetPos - dir * i;
                        if (!IsInsideBoard(pos, board)) break;
                        if (!PositionAllowed(pos)) continue;
                        result.Add(pos);
                    }
                }
            }

            return result.Distinct().ToList();
        }

        // --- Linear AOE:
        if (skill is LinearAOESkillSO linear)
        {
            Vector2Int start = user.boardPosition;
            Vector2Int delta = targetPos - start;

            Vector2Int dir;
            if (linear.allowDiagonal)
            {
                dir = new Vector2Int(Mathf.Clamp(delta.x, -1, 1), Mathf.Clamp(delta.y, -1, 1));
                if (dir == Vector2Int.zero) return result;
            }
            else
            {
                if (Mathf.Abs(delta.x) >= Mathf.Abs(delta.y))
                    dir = new Vector2Int(Mathf.Clamp(delta.x, -1, 1), 0);
                else
                    dir = new Vector2Int(0, Mathf.Clamp(delta.y, -1, 1));
                if (dir == Vector2Int.zero) return result;
            }

            bool isDiag = (Mathf.Abs(dir.x) == 1 && Mathf.Abs(dir.y) == 1);
            int effectiveLen = isDiag ? linear.diagonalLength : linear.length;

            int dist = Mathf.Max(Mathf.Abs(delta.x), Mathf.Abs(delta.y));
            if (dist >= 1 && dist <= effectiveLen)
            {
                if (PositionAllowed(targetPos))
                    result.Add(targetPos);
            }
            return result.Distinct().ToList();
        }

        // Linear ultimate
        if (skill is LinearAOEUltimateSkillSO linearUlt)
        {
            Vector2Int start = user.boardPosition;
            Vector2Int delta = targetPos - start;

            Vector2Int dir;
            if (linearUlt.allowDiagonal)
            {
                dir = new Vector2Int(Mathf.Clamp(delta.x, -1, 1), Mathf.Clamp(delta.y, -1, 1));
                if (dir == Vector2Int.zero) return result;
            }
            else
            {
                if (Mathf.Abs(delta.x) >= Mathf.Abs(delta.y))
                    dir = new Vector2Int(Mathf.Clamp(delta.x, -1, 1), 0);
                else
                    dir = new Vector2Int(0, Mathf.Clamp(delta.y, -1, 1));
                if (dir == Vector2Int.zero) return result;
            }

            bool isDiag = (Mathf.Abs(dir.x) == 1 && Mathf.Abs(dir.y) == 1);
            int effectiveLen = isDiag ? linearUlt.diagonalLength : linearUlt.length;

            int dist = Mathf.Max(Mathf.Abs(delta.x), Mathf.Abs(delta.y));
            if (dist >= 1 && dist <= effectiveLen)
            {
                if (PositionAllowed(targetPos))
                    result.Add(targetPos);
            }
            return result.Distinct().ToList();
        }

        // fallback
        if (PositionAllowed(targetPos)) result.Add(targetPos);
        return result.Distinct().ToList();
    }

    /// <summary>
    /// Попробовать найти любую свободную соседнюю клетку (в порядке: X-step, Y-step, other dirs)
    /// </summary>
    private bool TryMoveToAnyAdjacentFree(Vector2Int cur, Vector2Int target, PieceComponent pc)
    {
        var options = new List<Vector2Int>();

        int dx = (int)Mathf.Sign(target.x - cur.x);
        int dy = (int)Mathf.Sign(target.y - cur.y);

        // приоритет: шаг по X, по Y, затем остальные соседние
        options.Add(new Vector2Int(cur.x + dx, cur.y));
        options.Add(new Vector2Int(cur.x, cur.y + dy));
        options.Add(new Vector2Int(cur.x - dx, cur.y));
        options.Add(new Vector2Int(cur.x, cur.y - dy));

        foreach (var s in options)
        {
            if (!IsInsideBoard(s)) continue;
            TileComponent nextTile = BoardManager.Instance.FindTileByPosition(s);
            if (nextTile != null && (nextTile.currentPiece == null || nextTile.currentPiece == pc.gameObject))
            {
                TileComponent prevTile = BoardManager.Instance.FindTileByPosition(cur);
                // Тратим стамину
                if (!TurnManager.Instance.HasEnoughStamina(pc.GetMoveCost())) return false;
                TurnManager.Instance.SpendStamina(pc.GetMoveCost());

                Vector3 targetPos = nextTile.transform.position;
                targetPos.y = pc.transform.position.y;
                pc.SetPosition(targetPos, 1.1f);

                if (prevTile != null && prevTile.currentPiece == pc.gameObject)
                    prevTile.currentPiece = null;
                nextTile.currentPiece = pc.gameObject;
                pc.hasMoved = true;
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// Оценивает ожидаемый урон от скилла для одной цели (суммирует все DamageEffect.damageAmount).
    /// Если в скилле нет DamageEffect'ов, возвращает owner.GetDamage() как fallback.
    /// </summary>
    private int EstimateSkillDamage(SkillSO skill, PieceComponent owner)
    {
        if (skill == null) return 0;

        // Если есть эффекты DamageEffect — суммируем их damageAmount (простая оценка)
        if (skill.effects != null && skill.effects.Count > 0)
        {
            int total = skill.effects
                .OfType<DamageEffect>()     // using System.Linq уже должен быть в файле
                .Sum(d => d != null ? d.damageAmount : 0);

            if (total > 0) return total;
        }

        // fallback — используем базовый урон юнита
        return owner != null ? owner.GetDamage() : 0;
    }

    // -------------------- НОВОЕ: эвристика / помощники для AI --------------------

    /// <summary>
    /// Оценивает кандидатное применение скилла/ульт (чем больше — тем лучше).
    /// affected — список поражаемых тайлов для данного castPos (skill.GetAffectedTiles).
    /// basePriority — базовый приоритет из SkillSO.aiPriority (и +200 если ульта).
    /// </summary>
    private int EvaluateCandidate(SkillSO skill, PieceComponent pc, Vector2Int castPos, List<TileComponent> affected, int basePriority, TileComponent[,] board)
    {
        if (pc == null || affected == null) return basePriority;

        int enemiesHit = 0;
        int alliesHit = 0;
        int kills = 0;
        int sumEnemyValue = 0;

        // Оцениваем ожидаемый урон от скилла (на одну цель)
        int estDamage = EstimateSkillDamage(skill, pc);

        foreach (var t in affected)
        {
            if (t == null || t.currentPiece == null) continue;
            var tp = t.currentPiece.GetComponent<PieceComponent>();
            if (tp == null || !tp.IsAlive) continue;

            if (tp.team != pc.team)
            {
                enemiesHit++;
                sumEnemyValue += GetUnitValue(tp);
                if (tp.GetCurrentHealth() <= estDamage)
                    kills++;
            }
            else
            {
                alliesHit++;
            }
        }

        // Риск — сколько вражеских юнитов вокруг castPos (8-окрестность)
        int retaliation = CountEnemiesNearPosition(castPos, pc.team, board);

        float hpRatio = (pc.GetMaxHealth() > 0) ? (float)pc.GetCurrentHealth() / pc.GetMaxHealth() : 1f;
        bool lowHP = hpRatio < 0.30f;

        int score = basePriority;
        score += enemiesHit * weightEnemies;
        score += kills * weightKills;
        score += sumEnemyValue * weightValue;
        score -= alliesHit * weightAlliesPenalty;
        score -= retaliation * weightRetaliation;
        if (skill.isUltimate) score += weightUltimateBonus;
        if (lowHP) score -= weightLowHpPenalty;

        if (enemiesHit == 0 && alliesHit > 0)
            score -= 100;

        return score;
    }

    /// <summary>
    /// Простейшая эвристическая "ценность" юнита. Король/важ. юниты более ценны.
    /// Подставляй свои правила (KingComponent, теги, типы и т.д.)
    /// </summary>
    private int GetUnitValue(PieceComponent pc)
    {
        if (pc == null) return 0;
        // Если есть специальный тип KingComponent — делаем большой вес
        if (pc is KingComponent) return 200;
        // Можно добавить другие типы (Rook, Queen) по большей ценности
        // fallback — стандартное значение
        return 30;
    }

    /// <summary>
    /// Считает количество вражеских юнитов в соседних клетках (8-окрестность) от pos.
    /// Это грубая оценка того, сколько может "отвечать" на наступление.
    /// </summary>
    private int CountEnemiesNearPosition(Vector2Int pos, int myTeam, TileComponent[,] board)
    {
        if (board == null) return 0;
        int maxX = board.GetLength(0);
        int maxY = board.GetLength(1);
        int count = 0;
        for (int dx = -1; dx <= 1; dx++)
        {
            for (int dy = -1; dy <= 1; dy++)
            {
                if (dx == 0 && dy == 0) continue;
                int nx = pos.x + dx;
                int ny = pos.y + dy;
                if (nx < 0 || nx >= maxX || ny < 0 || ny >= maxY) continue;
                var tile = board[nx, ny];
                if (tile == null || tile.currentPiece == null) continue;
                var pc = tile.currentPiece.GetComponent<PieceComponent>();
                if (pc != null && pc.IsAlive && pc.team != myTeam) count++;
            }
        }
        return count;
    }
}
