using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class AssignedSkillSlot : MonoBehaviour
{
    [Header("UI")]
    public Image icon;
    public TextMeshProUGUI label;
    public Button removeButton;
    public Button slotButton; // основная кликабельная область (может быть тот же объект, что и remove, но лучше отдельный)
    public Image backgroundImage;

    private int slotIndex;
    private bool isUltimateSlot = false;
    private SkillSO currentSkill;

    // Сохранённое событие для совместимости с существующим кодом (DeckPanelManager подписывается на Panel).
    // Этот event вызывается локально и перехватывается Panel (PieceDetailsPanel), а Panel уже вызывает внешние события.
    public Action<int> OnRemoveRequested;

    // Новые события: к ним может подписаться Panel/бекенд напрямую, если нужно.
    public Action<int, bool> OnSlotClicked; // slotIndex, isUltimate
    public Action<int, bool> OnRemoveRequestedWithFlag; // slotIndex, isUltimate

    public void Init(int index, bool isUltimate = false)
    {
        slotIndex = index;
        isUltimateSlot = isUltimate;

        if (removeButton != null)
        {
            removeButton.onClick.RemoveAllListeners();
            removeButton.onClick.AddListener(() =>
            {
                OnRemoveRequested?.Invoke(slotIndex);
                OnRemoveRequestedWithFlag?.Invoke(slotIndex, isUltimateSlot);
            });
        }

        if (slotButton != null)
        {
            slotButton.onClick.RemoveAllListeners();
            slotButton.onClick.AddListener(() =>
            {
                OnSlotClicked?.Invoke(slotIndex, isUltimateSlot);
            });
        }

        SetEmpty();
    }

    public void SetSkill(SkillSO skill)
    {
        currentSkill = skill;

        if (icon != null)
        {
            icon.sprite = skill?.icon;
            icon.enabled = skill != null;
        }

        if (label != null)
        {
            label.text = skill != null ? (string.IsNullOrEmpty(skill.skillName) ? skill.name : skill.skillName) : "Empty";
        }

        if (removeButton != null)
            removeButton.gameObject.SetActive(skill != null);

        if (backgroundImage != null)
            backgroundImage.enabled = (skill != null);
    }

    public void SetEmpty()
    {
        currentSkill = null;
        if (icon != null) { icon.sprite = null; icon.enabled = false; }
        if (label != null) label.text = "Empty";
        if (removeButton != null) removeButton.gameObject.SetActive(false);
        if (backgroundImage != null) backgroundImage.enabled = false;
    }

    public void PulseHighlight(float duration = 0.25f)
    {
        if (backgroundImage == null) return;
        StopAllCoroutines();
        StartCoroutine(PulseCoroutine(duration));
    }

    private System.Collections.IEnumerator PulseCoroutine(float duration)
    {
        var orig = backgroundImage.color;
        var highlight = Color.Lerp(orig, Color.green, 0.6f);
        float half = duration * 0.5f;
        float t = 0f;
        while (t < half)
        {
            t += Time.unscaledDeltaTime;
            backgroundImage.color = Color.Lerp(orig, highlight, t / half);
            yield return null;
        }
        t = 0f;
        while (t < half)
        {
            t += Time.unscaledDeltaTime;
            backgroundImage.color = Color.Lerp(highlight, orig, t / half);
            yield return null;
        }
        backgroundImage.color = orig;
    }
}
