using UnityEngine;
using UnityEngine.EventSystems;

public class SkillTooltipHandler : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    public SkillSO skillData;

    public void OnPointerEnter(PointerEventData eventData)
    {
        RectTransform rt = GetComponent<RectTransform>();
        SkillTooltipUI.Instance.Show(skillData, rt);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (!PieceMover_NewInput.Instance.IsInSkillTargetingMode())
        {
            SkillTooltipUI.Instance.Hide();
        }
    }
}