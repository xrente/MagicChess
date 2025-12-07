using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class PieceMover_NewInput : MonoBehaviour
{
    // === Singleton ===
    public static PieceMover_NewInput Instance;

    // === Board & Masks ===
    public TileComponent[,] board;
    public LayerMask pieceMask;
    public LayerMask tileMask;

    // cached camera
    private Camera mainCam;

    // === Selection & Highlight ===
    private GameObject selectedPiece;
    private PieceComponent lastTargetedEnemy = null;
    private Highlighter selectedPieceHighlighter = null;
    private Highlighter highlightedEnemyHighlighter = null;
    private TileComponent lastHoveredTile;
    private bool isEnemyOnlyHovered = false;

    private List<TileHighlighter> highlightedTiles = new();
    private List<TileHighlighter> aoeHighlightTiles = new();
    private List<TileComponent> currentAvailableTiles = new();
    private List<TileComponent> currentAttackableTiles = new();

    // === Skill Targeting ===
    private int selectedSkillIndex = -1;
    private bool skillTargetingMode = false;
    private Vector2Int lastSkillHoverPos = new Vector2Int(-1, -1);

    // === Input Lock ===
    private bool inputLocked = false;

    public int GetSelectedSkillIndex() => selectedSkillIndex;
    public bool IsInSkillTargetingMode() => skillTargetingMode;
    public PieceComponent LastTargetedEnemy => lastTargetedEnemy;
    private bool inputConsumedThisFrame = false;

    private void Awake()
    {
        Instance = this;
        mainCam = Camera.main;
    }

    void Update()
    {
        if (GameManager.Instance?.gameOver ?? true) return;
        if (inputLocked) return; // блокируем ввод пока идёт анимация/корутина

        inputConsumedThisFrame = false;

        HandleSkillHotkeys();
        if (!inputConsumedThisFrame)
            HandleSkillClick();
        if (!inputConsumedThisFrame)
            HandleTileClick();
        if (!inputConsumedThisFrame)
            HandleTileHover();
    }

    #region Input Handling

    private void HandleSkillHotkeys()
    {
        if (Keyboard.current.digit1Key.wasPressedThisFrame) SelectSkill(0);
        if (Keyboard.current.digit2Key.wasPressedThisFrame) SelectSkill(1);
        if (Keyboard.current.digit3Key.wasPressedThisFrame) SelectSkill(2);
        if (Keyboard.current.digit4Key.wasPressedThisFrame) SelectUltimate();
    }

    private void HandleSkillClick()
    {
        if (!skillTargetingMode || selectedPiece == null || !Mouse.current.leftButton.wasPressedThisFrame) return;
        if (!TryGetTileUnderCursor(out TileComponent skillTile)) return;

        Vector2Int clickedPos = skillTile.boardPosition;

        if (clickedPos == lastSkillHoverPos)
        {
            if (!currentAttackableTiles.Contains(skillTile)) return;

            PieceComponent pc = selectedPiece.GetComponent<PieceComponent>();

            // Применение: обычный скилл или ульта
            if (selectedSkillIndex >= 0)
                pc.TryUseSkill(selectedSkillIndex, clickedPos);
            else
                pc.TryUseUltimate(clickedPos);

            ExitSkillTargetingMode();
            ShowAvailableMoves(selectedPiece);
            UnitInfoPanel.Instance.Refresh();

            inputConsumedThisFrame = true;
            return;
        }
        else
        {
            lastSkillHoverPos = clickedPos;

            if (selectedSkillIndex >= 0)
                HighlightSkillArea(clickedPos);
            else
                HighlightUltimateArea(clickedPos); // <-- превью ульты
        }
    }

    private void HandleTileClick()
    {
        if (!Mouse.current.leftButton.wasPressedThisFrame) return;
        if (!TryGetTileUnderCursor(out TileComponent tile)) return;

        // Если в РПС, не даем перемещать фигуру
        if (skillTargetingMode) return;

        PieceComponent clickedPiece = tile.currentPiece?.GetComponent<PieceComponent>();

        if (clickedPiece != null)
        {
            // Если клик по своей фигуре
            if (clickedPiece.team == TurnManager.Instance.currentTeam)
            {
                // Если кликнули по выбранной своей фигуре, отменяем выбор
                if (clickedPiece.gameObject == selectedPiece)
                {
                    DeselectPiece();  // Отмена выделения
                    return;  // Останавливаем дальнейшую обработку
                }
                // Выбираем свою фигуру
                SelectPiece(clickedPiece);
                return;
            }

            // Если клик по врагу
            if (clickedPiece.team != TurnManager.Instance.currentTeam)
            {
                HandleEnemyClick(tile, clickedPiece);
                return;
            }
        }

        // Если клетка пуста, а фигура выбрана, пытаемся переместить
        if (selectedPiece != null)
        {
            HandleAllyClick(tile, clickedPiece);
        }
    }

    public void LockInput()
    {
        inputLocked = true;
    }

    public void UnlockInput()
    {
        inputLocked = false;
    }

    #endregion

    #region Skill Logic

    public void SelectSkill(int index)
    {
        if (selectedPiece == null) return;

        PieceComponent piece = selectedPiece.GetComponent<PieceComponent>();

        // toggle: если в режиме ульты, выйдем
        if (skillTargetingMode && selectedSkillIndex == -1)
        {
            ExitSkillTargetingMode();
        }

        if (index == selectedSkillIndex && skillTargetingMode)
        {
            ExitSkillTargetingMode(true);
            return;
        }

        if (piece == null) return;

        // берем runtime-скиллы из SkillHandler (источник правды)
        var runtimeSkills = piece.Skills?.GetAllSkills();
        if (runtimeSkills == null || index < 0 || index >= runtimeSkills.Count) return;

        var skill = runtimeSkills[index];
        // пустой слот — не используем скилл
        if (skill == null) return;

        // проверяем ресурсы/кулдаун
        if (piece.GetCurrentMana() < skill.manaCost || piece.GetSkillCooldown(index) > 0) return;

        // Очищаем предыдущие AOE-подсветки и общие подсветки
        ClearSkillState();

        selectedSkillIndex = index;
        skillTargetingMode = true;
        lastSkillHoverPos = new Vector2Int(-1, -1);

        UnitInfoPanel.Instance.HighlightUltimateButton(false);
        UnitInfoPanel.Instance.HighlightSkillButton(index);

        selectedPieceHighlighter ??= selectedPiece.GetComponentInParent<Highlighter>();
        selectedPieceHighlighter.Highlight();

        SkillTooltipUI.Instance.Show(skill, UnitInfoPanel.Instance.skillButtons[index].GetComponent<RectTransform>());

        ShowSkillTargetableTiles(piece);
    }

    public void EnterUltimateTargeting(PieceComponent piece)
    {
        // toggle behavior: if we are already in ultimate mode, exit
        if (skillTargetingMode && selectedSkillIndex == -1)
        {
            ExitSkillTargetingMode(true);
            return;
        }

        // If in skill mode, exit it first
        if (skillTargetingMode && selectedSkillIndex >= 0)
        {
            ExitSkillTargetingMode();
        }

        // Clear prior visuals/states
        ClearSkillState();

        selectedPiece = piece.gameObject;
        selectedSkillIndex = -1;
        skillTargetingMode = true;
        lastSkillHoverPos = new Vector2Int(-1, -1);

        selectedPieceHighlighter ??= selectedPiece.GetComponentInParent<Highlighter>();
        selectedPieceHighlighter.Highlight();

        UnitInfoPanel.Instance.HighlightUltimateButton(true);
        var ult = piece.GetAssignedUltimateSkill();
        if (ult != null)
            SkillTooltipUI.Instance.Show(ult, UnitInfoPanel.Instance.ultimateButtonRect);

        ShowUltimateTargetableTiles(piece);
    }

    public void SelectUltimate()
    {
        if (selectedPiece == null) return;

        var piece = selectedPiece.GetComponent<PieceComponent>();
        if (piece == null || piece.GetAssignedUltimateSkill() == null) return;

        // toggle
        if (skillTargetingMode && selectedSkillIndex == -1)
        {
            ExitSkillTargetingMode(true);
            return;
        }

        if (!piece.Ultimates.IsReady()) return;

        EnterUltimateTargeting(piece);
    }

    private void ExitSkillTargetingMode(bool cancelOnly = false)
    {
        // Clear visuals and state for skill mode
        ClearSkillState();

        // If we are cancelling (i.e. should preserve selection), restore selection visuals & movement highlights
        if (cancelOnly && selectedPiece != null)
        {
            selectedPieceHighlighter ??= selectedPiece.GetComponentInParent<Highlighter>();
            selectedPieceHighlighter.Highlight();
            ShowAvailableMoves(selectedPiece);
        }
    }

    #endregion

    #region Selection Logic

    private void SelectPiece(PieceComponent piece)
    {
        if (piece == null) return;

        // Clear previous own highlights (moves/attacks)
        ClearOwnHighlightsOnly();

        selectedPiece = piece.gameObject;
        selectedPieceHighlighter = selectedPiece.GetComponentInParent<Highlighter>();
        selectedPieceHighlighter?.Highlight();

        Debug.Log("Выбрана фигура: " + selectedPiece.name);
        ShowAvailableMoves(selectedPiece);
    }

    private void HandleEnemyClick(TileComponent tile, PieceComponent enemy)
    {
        if (enemy == null) return;

        if (selectedPiece != null)
        {
            PieceComponent attacker = selectedPiece.GetComponent<PieceComponent>();

            if (enemy == lastTargetedEnemy && currentAttackableTiles.Contains(tile))
            {
                if (!TurnManager.Instance.HasEnoughStamina(attacker.GetAttackCost())) return;

                TurnManager.Instance.SpendStamina(attacker.GetAttackCost());
                LoggerManager.Instance.LogAction($"{attacker.GetDisplayName()} атакует {enemy.GetDisplayName()} и наносит {attacker.GetDamage()} урона.");

                int prevHP = enemy.GetCurrentHealth();
                // используем тип атаки атакующего (дефолтный из stats)
                int damage = attacker.GetDamage();
                AttackType atkType = attacker.GetAttackType();

                enemy.TakeDamageOfType(damage, atkType);
                //attacker.StartAttack(enemy.gameObject);

                // Пополняем заряд только если реально сняли HP
                if (enemy.GetCurrentHealth() < prevHP)
                {
                    attacker?.Ultimates?.AddChargeFromHit();
                }

                lastTargetedEnemy = null;
                isEnemyOnlyHovered = false;
                ShowAvailableMoves(selectedPiece);
                return;
            }
        }

        // Если клик просто для выделения врага
        if (enemy == lastTargetedEnemy)
        {
            ClearEnemySelection();
            return;
        }

        highlightedEnemyHighlighter?.Unhighlight();
        highlightedEnemyHighlighter = enemy.GetComponentInParent<Highlighter>();
        highlightedEnemyHighlighter?.Highlight();

        EnemyInfoPanel.Instance.Show(enemy);
        lastTargetedEnemy = enemy;
        isEnemyOnlyHovered = selectedPiece == null;
    }

    private void HandleAllyClick(TileComponent tile, PieceComponent clickedPiece)
    {
        PieceComponent current = selectedPiece.GetComponent<PieceComponent>();

        // Если клик по выбранной фигуре, отменяем выбор
        if (clickedPiece == current)
        {
            DeselectPiece();
            return;
        }

        if (clickedPiece == null && currentAvailableTiles.Contains(tile))
        {
            if (!TurnManager.Instance.HasEnoughStamina(current.GetMoveCost())) return;
            HandleMovement(current, tile);
        }
        else if (clickedPiece != null && clickedPiece.team == current.team)
        {
            SelectPiece(clickedPiece);
        }
    }

    private void DeselectPiece()
    {
        if (selectedPiece == null) return;

        selectedPieceHighlighter?.Unhighlight();
        selectedPiece = null;
        selectedPieceHighlighter = null;

        // Убираем подсветку с клеток
        ClearOwnHighlightsOnly();
        UnitInfoPanel.Instance.Hide();
    }

    #endregion

    #region Helpers

    private bool TryGetTileUnderCursor(out TileComponent tile)
    {
        tile = null;
        Ray ray = (mainCam ?? Camera.main).ScreenPointToRay(Mouse.current.position.ReadValue());
        if (Physics.Raycast(ray, out RaycastHit hit, 100f, tileMask))
        {
            tile = hit.collider.GetComponent<TileComponent>();
            return tile != null;
        }
        return false;
    }

    private void HandleMovement(PieceComponent piece, TileComponent toTile)
    {
        if (toTile == null) return;

        // Тратим стамину за движение
        TurnManager.Instance.SpendStamina(piece.GetMoveCost());

        // Перемещение
        Vector2Int oldPos = piece.boardPosition;
        Vector3 targetPos = toTile.transform.position;
        targetPos.y = piece.transform.position.y;
        piece.SetPosition(targetPos, 1.1f);

        // Обновляем клетку
        TileComponent prevTile = board[oldPos.x, oldPos.y];
        if (prevTile != null && prevTile.currentPiece == piece.gameObject)
        {
            prevTile.currentPiece = null;
        }

        toTile.currentPiece = piece.gameObject;
        piece.hasMoved = true;
        DeselectPiece();
    }

    #endregion

    #region Highlighting & Visuals

    private void ShowAvailableMoves(GameObject pieceObj, bool onlyAttacks = false)
    {
        if (pieceObj == null) return;

        // Ensure previous highlights are cleared (moves/attacks)
        ClearOwnHighlightsOnly();

        PieceComponent pc = pieceObj.GetComponent<PieceComponent>();
        if (!skillTargetingMode)
            UnitInfoPanel.Instance.Show(pc);
        else
            UnitInfoPanel.Instance.Refresh();

        if (pc == null || pc.data == null) return;

        Vector2Int pos = pc.boardPosition;

        if (!onlyAttacks)
            currentAvailableTiles = GetMovableTiles(pc, pos);
        else
            currentAvailableTiles.Clear();

        currentAttackableTiles = GetAttackableTiles(pc, pos);
    }

    private List<TileComponent> GetMovableTiles(PieceComponent pc, Vector2Int pos)
    {
        List<TileComponent> result = new();

        if (pc.data.movementPattern != null)
        {
            List<GameObject> moveTiles = pc.data.movementPattern.GetAvailableTiles(pos, board, pc);
            foreach (GameObject obj in moveTiles)
            {
                TileComponent tile = obj.GetComponent<TileComponent>();
                if (tile != null)
                {
                    result.Add(tile);
                    var highlighter = tile.GetComponent<TileHighlighter>();
                    highlighter?.ShowMoveHint();
                    highlightedTiles.Add(highlighter);
                }
            }
        }

        return result;
    }

    private List<TileComponent> GetAttackableTiles(PieceComponent pc, Vector2Int pos)
    {
        List<TileComponent> result = new();

        if (pc.data.attackPattern != null)
        {
            List<GameObject> attackTiles = pc.data.attackPattern.GetAttackableTiles(pos, board, pc.team);
            foreach (GameObject obj in attackTiles)
            {
                TileComponent tile = obj.GetComponent<TileComponent>();
                if (tile == null) continue;

                TileHighlighter th = tile.GetComponent<TileHighlighter>();
                if (th != null)
                {
                    if (currentAvailableTiles.Contains(tile))
                        th.ShowBothHint();
                    else
                        th.ShowAttackHint();

                    highlightedTiles.Add(th);
                }

                result.Add(tile);
            }
        }

        return result;
    }

    private void ShowSkillTargetableTiles(PieceComponent pc)
    {
        // Clear prior hints (but keep enemy highlights)
        ClearOwnHighlightsOnly();

        if (pc == null || pc.data == null || pc.data.attackPattern == null) return;

        // Получаем текущий выбранный скилл (может быть -1, тогда метод не должен вызываться)
        SkillSO skill = null;
        var runtimeSkills = pc?.Skills?.GetAllSkills();
        if (runtimeSkills != null && selectedSkillIndex >= 0 && selectedSkillIndex < runtimeSkills.Count)
            skill = runtimeSkills[selectedSkillIndex];

        // Берём клетки, куда можно навести скилл
        currentAttackableTiles.Clear();
        highlightedTiles.Clear();

        var targets = pc.data.attackPattern.GetAttackableTiles(pc.boardPosition, board, pc.team, skill != null && skill.canTargetSelf);
        foreach (GameObject obj in targets)
        {
            TileComponent tile = obj.GetComponent<TileComponent>();
            if (tile == null) continue;

            // Если это клетка с самим кастером и скилл не разрешает target self — пропускаем
            if (tile.currentPiece != null && tile.currentPiece == pc.gameObject && (skill == null || !skill.canTargetSelf))
                continue;

            var th = tile.GetComponent<TileHighlighter>();
            th?.ShowAttackHint();

            if (!currentAttackableTiles.Contains(tile))
                currentAttackableTiles.Add(tile);
            highlightedTiles.Add(th);
        }
    }

    private void ShowUltimateTargetableTiles(PieceComponent piece)
    {
        // Clear prior hints (but keep enemy highlights)
        ClearOwnHighlightsOnly();

        currentAttackableTiles.Clear();
        highlightedTiles.Clear();

        if (piece?.data?.attackPattern == null) return;

        SkillSO ultSkill = piece.GetAssignedUltimateSkill();

        var targets = piece.data.attackPattern.GetAttackableTiles(piece.boardPosition, board, piece.team, ultSkill != null && ultSkill.canTargetSelf);
        foreach (GameObject obj in targets)
        {
            TileComponent tile = obj.GetComponent<TileComponent>();
            if (tile == null) continue;

            // Если это клетка с самим кастером и ульта не разрешает таргет на себя — пропускаем
            if (tile.currentPiece != null && tile.currentPiece == piece.gameObject && (ultSkill == null || !ultSkill.canTargetSelf))
                continue;

            var th = tile.GetComponent<TileHighlighter>();
            th?.ShowAttackHint();

            if (!currentAttackableTiles.Contains(tile))
                currentAttackableTiles.Add(tile);
            highlightedTiles.Add(th);
        }
    }

    private void HighlightSkillArea(Vector2Int center)
    {
        ClearAOEOnly();
        RestoreAttackTileHints();

        selectedPieceHighlighter?.Highlight();

        PieceComponent pc = selectedPiece?.GetComponent<PieceComponent>();
        var runtimeSkills = pc?.Skills?.GetAllSkills();
        if (pc == null || runtimeSkills == null || selectedSkillIndex < 0 || selectedSkillIndex >= runtimeSkills.Count) return;

        SkillSO skill = runtimeSkills[selectedSkillIndex];
        if (skill == null) return;

        // Проверяем, что кликнутый тайл вообще входит в атакуемые (центры)
        if (!currentAttackableTiles.Exists(t => t.boardPosition == center)) return;

        // Получаем список тайлов которые реально будет затронут скилл
        var tiles = skill.GetAffectedTiles(center, board, pc);
        if (tiles == null || tiles.Count == 0) return;

        foreach (var tile in tiles)
        {
            if (tile == null) continue;

            var th = tile.GetComponent<TileHighlighter>();
            if (th != null)
            {
                // Если тайл также содержится в списке "attackable" — показываем пересечение
                if (currentAttackableTiles.Contains(tile))
                    th.ShowSkillOverlapHint();
                else
                    th.ShowSkillHint();

                aoeHighlightTiles.Add(th);
            }
        }
    }

    private void HighlightUltimateArea(Vector2Int center)
    {
        ClearAOEOnly();
        RestoreAttackTileHints();
        selectedPieceHighlighter?.Highlight();

        PieceComponent pc = selectedPiece?.GetComponent<PieceComponent>();
        if (pc == null) return;

        // Наводиться можно только на разрешённые клетки
        if (!currentAttackableTiles.Exists(t => t.boardPosition == center)) return;

        SkillSO ultSkill = pc.GetAssignedUltimateSkill();
        if (ultSkill == null) return;

        var tiles = ultSkill.GetAffectedTiles(center, board, pc);
        if (tiles == null || tiles.Count == 0) return;

        foreach (var tile in tiles)
        {
            if (tile == null) continue;

            var th = tile.GetComponent<TileHighlighter>();
            if (th != null)
            {
                if (currentAttackableTiles.Contains(tile))
                    th.ShowSkillOverlapHint();
                else
                    th.ShowSkillHint();
                aoeHighlightTiles.Add(th);
            }
        }
    }

    private void RestoreAttackTileHints()
    {
        foreach (var tile in currentAttackableTiles)
        {
            tile.GetComponent<TileHighlighter>()?.ShowAttackHint();
        }
    }

    private bool IsInsideBoard(Vector2Int pos)
    {
        return pos.x >= 0 && pos.x < board.GetLength(0) &&
               pos.y >= 0 && pos.y < board.GetLength(1);
    }

    private void HandleTileHover()
    {
        if (TryGetTileUnderCursor(out TileComponent tile))
        {
            if (tile != lastHoveredTile)
            {
                // скрываем у старой фигуры
                if (lastHoveredTile?.currentPiece != null)
                    lastHoveredTile.currentPiece.GetComponent<PieceComponent>()?.healthBarInstance?.Hide();

                // показываем у новой
                if (tile?.currentPiece != null)
                    tile.currentPiece.GetComponent<PieceComponent>()?.healthBarInstance?.Show();

                lastHoveredTile = tile;
            }
        }
        else
        {
            // скрываем если ни на что не наведено
            if (lastHoveredTile?.currentPiece != null)
                lastHoveredTile.currentPiece.GetComponent<PieceComponent>()?.healthBarInstance?.Hide();
            lastHoveredTile = null;
        }
    }

    #endregion

    #region Highlight Clearing

    private void ClearAOEOnly()
    {
        foreach (var tile in aoeHighlightTiles)
            tile.ClearHint();

        aoeHighlightTiles.Clear();
    }

    private void UnhighlightAllTiles()
    {
        foreach (var tile in highlightedTiles)
            tile.ClearHint();

        highlightedTiles.Clear();
        currentAvailableTiles.Clear();
        currentAttackableTiles.Clear();

        selectedPieceHighlighter?.Unhighlight();
        selectedPieceHighlighter = null;

        highlightedEnemyHighlighter?.Unhighlight();
        highlightedEnemyHighlighter = null;
    }

    private void ClearOwnHighlightsOnly()
    {
        foreach (var tile in highlightedTiles)
            tile.ClearHint();

        highlightedTiles.Clear();
        currentAvailableTiles.Clear();
        currentAttackableTiles.Clear();

        selectedPieceHighlighter?.Unhighlight();
        selectedPieceHighlighter = null;
        // Враг остаётся подсвеченным
    }

    /// <summary>
    /// Полная очистка состояния режима таргетинга: подсветки AOE, подсветки тайлов, тултипы и UI.
    /// </summary>
    private void ClearSkillState()
    {
        // disable mode flags early so hover won't re-trigger visuals
        skillTargetingMode = false;
        selectedSkillIndex = -1;
        lastSkillHoverPos = new Vector2Int(-1, -1);

        // Hide tooltip and UI highlights
        SkillTooltipUI.Instance?.Hide();
        UnitInfoPanel.Instance?.HighlightSkillButton(-1);
        UnitInfoPanel.Instance?.HighlightUltimateButton(false);

        // Clear AOE highlights
        foreach (var th in aoeHighlightTiles)
            th.ClearHint();
        aoeHighlightTiles.Clear();

        // Clear normal highlights (moves/attacks)
        foreach (var th in highlightedTiles)
            th.ClearHint();
        highlightedTiles.Clear();

        currentAvailableTiles.Clear();
        currentAttackableTiles.Clear();

        // Unhighlight selection highlighter, but keep selectedPiece (selection itself)
        selectedPieceHighlighter?.Unhighlight();
        selectedPieceHighlighter = null;
    }

    // public helper: перерисовать подсветки для текущего выделенного юнита (если есть)
    public void RefreshSelectionHighlights()
    {
        if (selectedPiece != null)
        {
            // Пересчитываем и показываем доступные ходы/атаки для текущей выбранной фигуры
            ShowAvailableMoves(selectedPiece);
        }
    }

    #endregion

    #region Turn End Cleanup

    public void ClearSelectionAfterTurn()
    {
        ExitSkillTargetingMode();
        ClearAOEOnly();

        if (selectedPiece != null)
        {
            DeselectPiece();  // Обязательно очищаем выделение
        }

        lastTargetedEnemy = null;
        EnemyInfoPanel.Instance.Hide();

        UnhighlightAllTiles();
        UnitInfoPanel.Instance.Hide();
    }

    public void ClearEnemySelection()
    {
        lastTargetedEnemy = null;
        isEnemyOnlyHovered = false;
        EnemyInfoPanel.Instance.Hide();

        highlightedEnemyHighlighter?.Unhighlight();
        highlightedEnemyHighlighter = null;
    }

    #endregion
}