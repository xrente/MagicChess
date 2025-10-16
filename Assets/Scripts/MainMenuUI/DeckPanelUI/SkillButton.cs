using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
///  нопка скилла в списке доступных у фигуры.
/// —обыти€ передают сам SkillSO при клике.
/// </summary>
public class SkillButton : MonoBehaviour
{
    [Header("UI")]
    public Image icon;
    public TextMeshProUGUI titleText;
    public Button assignButton;
    public Button infoButton;
    public TextMeshProUGUI cooldownText;

    private SkillSO skill;

    // —обыти€: внешний код подписываетс€ и получает SkillSO
    public Action<SkillSO> OnAssignClicked;
    public Action<SkillSO> OnInfoClicked;

    /// <summary>
    /// »нициализаци€ кнопки.
    /// </summary>
    public void Init(SkillSO skillSO)
    {
        skill = skillSO;
        if (icon != null) icon.sprite = skill?.icon;
        if (titleText != null) titleText.text = skill != null ? (string.IsNullOrEmpty(skill.skillName) ? skill.name : skill.skillName) : "Ч";
        if (cooldownText != null) cooldownText.text = (skill != null) ? $"CD: {skill.cooldownTurns}" : "";

        if (assignButton != null)
        {
            assignButton.onClick.RemoveAllListeners();
            assignButton.onClick.AddListener(() => OnAssignClicked?.Invoke(skill));
            assignButton.interactable = skill != null;
        }

        if (infoButton != null)
        {
            infoButton.onClick.RemoveAllListeners();
            infoButton.onClick.AddListener(() => OnInfoClicked?.Invoke(skill));
            infoButton.interactable = skill != null;
        }
    }
}
