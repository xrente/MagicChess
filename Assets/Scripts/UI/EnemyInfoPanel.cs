using UnityEngine;
using TMPro;

public class EnemyInfoPanel : MonoBehaviour
{
    public static EnemyInfoPanel Instance;
    private PieceComponent currentTarget;

    [Header("UI Elements")]
    public GameObject panel;
    public TextMeshProUGUI nameText;
    public TextMeshProUGUI hpText;
    public TextMeshProUGUI physResText;
    public TextMeshProUGUI magResText;
    public TextMeshProUGUI attackText;
    public TextMeshProUGUI manaText;
    public TextMeshProUGUI staminaText;

    void Awake()
    {
        Instance = this;
        Hide();
    }

    public void Show(PieceComponent piece)
    {
        if (piece == null || piece.data.stats == null)
        {
            Hide();
            return;
        }

        // отписка от предыдущей цели
        if (currentTarget != null && currentTarget.Stats != null)
        {
            currentTarget.Stats.OnHealthChanged -= OnTargetHealthChanged;
            currentTarget.Stats.OnDeath -= OnTargetDied;
        }

        currentTarget = piece;

        // подписываемся на новую цель
        currentTarget.Stats.OnHealthChanged += OnTargetHealthChanged;
        currentTarget.Stats.OnDeath += OnTargetDied;

        nameText.text = piece.GetDisplayName();
        hpText.text = $"HP: {piece.GetCurrentHealth()}/{piece.GetMaxHealth()}";
        physResText.text = $"PhysRes: {piece.GetPhysicalResistance()}%";
        magResText.text = $"MagRes: {piece.GetMagicResistance()}%";
        attackText.text = $"Attack: {piece.GetDamage()}";
        manaText.text = $"Mana: {piece.GetCurrentMana()}/{piece.GetMaxMana()}";
        staminaText.text = $"Move: {piece.GetMoveCost()}  |  Attack: {piece.GetAttackCost()}";

        panel.SetActive(true);
    }

    public void Hide()
    {
        // отписка
        if (currentTarget != null && currentTarget.Stats != null)
        {
            currentTarget.Stats.OnHealthChanged -= OnTargetHealthChanged;
            currentTarget.Stats.OnDeath -= OnTargetDied;
        }

        panel.SetActive(false);
        currentTarget = null;
    }

    public void Refresh()
    {
        if (panel.activeSelf && currentTarget != null)
            Show(currentTarget);
    }

    private void OnTargetHealthChanged(int currentHP, int maxHP)
    {
        // просто обновляем отображение текущей цели
        Refresh();
    }

    private void OnTargetDied()
    {
        Hide(); // спрятать панель
    }
}
