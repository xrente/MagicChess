[System.Serializable]
public class BuffEffect : SkillEffect
{
    // Сохраняем ссылку на BuffSO для параметров (duration, значения и т.д.)
    public BuffSO buff; // назначаем в инспекторе готовый BuffSO

    public override void Apply(TileComponent tile, PieceComponent user, SkillSO skill)
    {
        if (tile == null || tile.currentPiece == null || buff == null || user == null || skill == null)
            return;

        var target = tile.currentPiece.GetComponent<PieceComponent>();
        if (target == null) return;

        // =========================
        // 1) правилиe: положительные баффы только на союзников (и на self только если skill.canTargetSelf)
        //    отрицательные — только на врагов.
        // =========================

        if (buff.isPositive)
        {
            // Запрещаем положительный бафф на вражескую цель
            if (target.team != user.team)
            {
                LoggerManager.Instance.LogWarning($"[BuffEffect] Нельзя применить бафф '{buff.buffName}' на противника ({target.GetDisplayName()}).");
                return;
            }

            // Если цель — сам кастер, то разрешаем только если skill.canTargetSelf == true
            if (target == user && !skill.canTargetSelf)
            {
                LoggerManager.Instance.LogWarning($"[BuffEffect] Скилл '{skill.GetDisplayName()}' не разрешает таргет на себя. Бафф не применён.");
                return;
            }

            // если цель — союзник (не сам) — применяем без дополнительных проверок
        }
        else
        {
            // дебафф: разрешён только на вражескую цель (включая любые враждебные юниты)
            if (target.team == user.team)
            {
                LoggerManager.Instance.LogWarning($"[BuffEffect] Нельзя применить дебафф '{buff.buffName}' на союзника ({target.GetDisplayName()}).");
                return;
            }
        }

        // Если дошли сюда — цель корректна, применяем бафф
        var data = buff.ToBuffData();
        target.ApplyBuff(data);
        LoggerManager.Instance.LogAction($"{user.GetDisplayName()} применяет {(buff.isPositive ? "бафф" : "дебафф")} '{buff.buffName}' к {target.GetDisplayName()}");

        // Покажем визуальный попап баффа (если у тебя есть метод ShowBuff)
        FloatingCombatTextManager.Instance?.ShowBuff(target.transform.position, buff.buffName, buff.isPositive, buff.icon);
    }
}
