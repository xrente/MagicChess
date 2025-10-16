using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Popup panel: показывает список SkillSO (ScrollRect -> Content) и отдаЄт выбор обратно через callback.
/// ѕоддерживает двухшаговый выбор: первый клик Ч предпросмотр (SkillPreviewPanel), второй клик / Apply Ч подтверждение.
/// “акже подсвечивает выбранную строку и даЄт возможность задать предикат проверки (например: запрет дубликатов).
/// </summary>
public class SkillSelectorPanel : MonoBehaviour
{
    [Header("UI")]
    public RectTransform contentParent; // Content of ScrollRect
    public SkillButton skillButtonPrefab;
    public Button closeButton;
    public CanvasGroup canvasGroup;
    public float fadeDuration = 0.12f;

    [Header("Optional preview prefab (assign in inspector on the selector prefab)")]
    public SkillPreviewPanel previewPanelPrefab;

    // Public callback invoked when user confirms selection
    private Action<SkillSO> onSelected;
    private List<SkillButton> spawned = new List<SkillButton>();

    // Runner-safe coroutine handle
    private Coroutine currentRoutine = null;

    // state for two-step selection
    private SkillSO pendingSkill = null;
    private SkillButton pendingButton = null;
    private SkillPreviewPanel previewInstance = null;

    // optional predicate provided by caller to validate candidate (returns true = isDuplicate/forbidden)
    private Func<SkillSO, bool> isForbiddenPredicate = null;

    private void Awake()
    {
        if (closeButton != null) closeButton.onClick.AddListener(Hide);
        if (canvasGroup == null) canvasGroup = GetComponent<CanvasGroup>();
        // Ensure initial hidden state (but do NOT StartCoroutine on inactive)
        HideInstant();

        UIEvents.OnPrimaryPanelChanged += HandlePrimaryPanelChanged;
        UIEvents.OnCloseAllPopups += HandleCloseAllPopups;
    }

    /// <summary>
    /// ѕоказывает панель с набором skills. onSelectedCallback будет вызван при подтверждении выбора.
    /// isForbidden: опционально Ч функци€, котора€ возвращает true если данный skill запрещЄн (например, дубликат).
    /// </summary>
    public void Show(List<SkillSO> skills, Action<SkillSO> onSelectedCallback, Func<SkillSO, bool> isForbidden = null)
    {
        onSelected = onSelectedCallback;
        isForbiddenPredicate = isForbidden;
        Rebuild(skills);

        // Ensure canvasGroup and GameObject active BEFORE starting animations/coroutines
        if (canvasGroup == null) canvasGroup = GetComponent<CanvasGroup>();
        if (!gameObject.activeSelf) gameObject.SetActive(true);

        // Prepare starting state
        if (canvasGroup != null)
        {
            canvasGroup.alpha = 0f;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;
        }

        // Cancel previous if exists
        if (currentRoutine != null)
        {
            CoroutineRunner.Instance.Cancel(currentRoutine);
            currentRoutine = null;
        }

        // Start fade in on runner
        currentRoutine = CoroutineRunner.Instance.Run(FadeIn());
    }

    public void Hide()
    {
        // hide preview if open
        HidePreviewImmediate();

        // If already inactive Ч ensure instant hide and return
        if (!gameObject.activeSelf)
        {
            HideInstant();
            return;
        }

        // Cancel previous
        if (currentRoutine != null)
        {
            CoroutineRunner.Instance.Cancel(currentRoutine);
            currentRoutine = null;
        }

        currentRoutine = CoroutineRunner.Instance.Run(FadeOut());
    }

    public void HideInstant()
    {
        ClearButtons();
        HidePreviewImmediate();

        if (canvasGroup != null)
        {
            canvasGroup.alpha = 0f;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;
        }
        // cancel running coroutine on runner if any
        if (currentRoutine != null)
        {
            CoroutineRunner.Instance.Cancel(currentRoutine);
            currentRoutine = null;
        }

        // keep object inactive
        gameObject.SetActive(false);
    }

    private IEnumerator FadeIn()
    {
        float t = 0f;
        float dur = Mathf.Max(0.0001f, fadeDuration);
        if (canvasGroup != null)
        {
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;
        }

        while (t < dur)
        {
            t += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01(t / dur);
            if (canvasGroup != null) canvasGroup.alpha = p;
            yield return null;
        }

        if (canvasGroup != null)
        {
            canvasGroup.alpha = 1f;
            canvasGroup.interactable = true;
            canvasGroup.blocksRaycasts = true;
        }

        currentRoutine = null;
    }

    private IEnumerator FadeOut()
    {
        float t = 0f;
        float dur = Mathf.Max(0.0001f, fadeDuration);
        if (canvasGroup != null)
        {
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;
        }

        float startAlpha = canvasGroup != null ? canvasGroup.alpha : 1f;

        while (t < dur)
        {
            t += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01(t / dur);
            if (canvasGroup != null) canvasGroup.alpha = Mathf.Lerp(startAlpha, 0f, p);
            yield return null;
        }

        if (canvasGroup != null)
        {
            canvasGroup.alpha = 0f;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;
        }

        ClearButtons();
        gameObject.SetActive(false);

        currentRoutine = null;
    }

    private void Rebuild(List<SkillSO> skills)
    {
        ClearButtons();

        // —брасываем состо€ние выбора Ч но не трогаем isForbiddenPredicate,
        // оно передаЄтс€ в Show(...) и должно сохран€тьс€.
        pendingSkill = null;
        pendingButton = null;

        if (skills == null || skillButtonPrefab == null || contentParent == null) return;

        foreach (var s in skills)
        {
            var b = Instantiate(skillButtonPrefab, contentParent);
            b.Init(s);

            // IMPORTANT: first click => preview; second click on same => confirm.
            b.OnAssignClicked += (sk) =>
            {
                HandleAssignClicked(b, sk);
            };

            // info button (if exists on skill button) Ч open tooltip or preview immediately
            b.OnInfoClicked += (sk) =>
            {
                // show preview for info as well
                ShowPreviewFor(b, sk);
            };

            spawned.Add(b);
        }
    }

    private void HandleAssignClicked(SkillButton button, SkillSO skill)
    {
        // if user clicked the same skill that is already pending -> confirm
        if (pendingSkill != null && pendingSkill == skill && pendingButton == button)
        {
            TryConfirmSelection(skill);
            return;
        }

        // otherwise set as pending and show preview
        ShowPreviewFor(button, skill);
    }

    private void ShowPreviewFor(SkillButton button, SkillSO skill)
    {
        // highlight selected button visually
        SetPendingButton(button);

        // create preview instance if absent
        if (previewInstance == null && previewPanelPrefab != null)
        {
            // instantiate under top-level canvas so it overlays properly
            var root = transform.root;
            previewInstance = Instantiate(previewPanelPrefab, root);

            // IMPORTANT: prefab's Awake() may set it inactive (HideImmediate),
            // so ensure the instance is active BEFORE calling Show() so coroutines can start.
            previewInstance.gameObject.SetActive(true);
        }
        else if (previewInstance != null && !previewInstance.gameObject.activeSelf)
        {
            // if preview existed but was hidden, reactivate so Show() can start coroutines.
            previewInstance.gameObject.SetActive(true);
        }

        // bring preview to front (optional but useful)
        if (previewInstance != null)
            previewInstance.transform.SetAsLastSibling();

        bool forbidden = false;
        if (isForbiddenPredicate != null)
            forbidden = isForbiddenPredicate.Invoke(skill);

        pendingSkill = skill;
        pendingButton = button;

        if (previewInstance != null)
        {
            // provide onApply callback which confirms selection (and will hide preview internally)
            previewInstance.Show(skill, () => {
                TryConfirmSelection(skill);
            });

            // enable/disable apply according to predicate
            previewInstance.SetApplyEnabled(!forbidden);
        }

        // also visually indicate disabled state on the button if forbidden
        UpdateButtonForbiddenVisual(button, forbidden);
    }

    private void UpdateButtonForbiddenVisual(SkillButton button, bool forbidden)
    {
        if (button == null) return;
        var img = button.GetComponent<Image>();
        if (img != null)
        {
            img.color = forbidden ? new Color(0.8f, 0.6f, 0.6f, 1f) : Color.white;
        }
    }

    private void SetPendingButton(SkillButton button)
    {
        // reset previous
        if (pendingButton != null && pendingButton != button)
        {
            var prevImg = pendingButton.GetComponent<Image>();
            if (prevImg != null) prevImg.color = Color.white;
        }

        pendingButton = button;
        // highlight current (soft highlight)
        if (pendingButton != null)
        {
            var img = pendingButton.GetComponent<Image>();
            if (img != null) img.color = new Color(0.9f, 1f, 0.9f, 1f); // light green
        }
    }

    private void TryConfirmSelection(SkillSO skill)
    {
        if (skill == null) return;

        // if forbidden -> ignore and optionally show a tiny feedback
        if (isForbiddenPredicate != null && isForbiddenPredicate(skill))
        {
            // feedback: pulse preview apply button disabled or flash
            if (previewInstance != null)
            {
                previewInstance.SetApplyEnabled(false);
            }
            Debug.Log("[SkillSelector] Selection blocked by predicate (duplicate or forbidden).");
            return;
        }

        // invoke external callback and hide
        onSelected?.Invoke(skill);

        // hide preview (animates out) and selector
        if (previewInstance != null)
        {
            previewInstance.Hide();
            // we don't Destroy previewInstance here; keep it for reuse (optional)
        }

        Hide();
    }

    private void HidePreviewImmediate()
    {
        if (previewInstance != null)
        {
            previewInstance.HideImmediate();
            // optional: Destroy(previewInstance.gameObject);
            // previewInstance = null;
        }
        pendingSkill = null;
        if (pendingButton != null)
        {
            var img = pendingButton.GetComponent<Image>();
            if (img != null) img.color = Color.white;
        }
        pendingButton = null;
    }

    private void ClearButtons()
    {
        foreach (var b in spawned) if (b != null) Destroy(b.gameObject);
        spawned.Clear();

        if (contentParent != null)
        {
            for (int i = contentParent.childCount - 1; i >= 0; i--)
                Destroy(contentParent.GetChild(i).gameObject);
        }
    }

    private void OnDestroy()
    {
        UIEvents.OnPrimaryPanelChanged -= HandlePrimaryPanelChanged;
        UIEvents.OnCloseAllPopups -= HandleCloseAllPopups;
    }

    private void HandlePrimaryPanelChanged(string activePanelName)
    {
        // ≈сли селектор открыт и активна€ панель изменилась Ч закрываем
        // ѕодстраховка: закрываем всегда (если хотите исключение Ч можно сравнивать с ownerPanelName)
        if (gameObject.activeInHierarchy)
        {
            Hide();
        }
    }

    private void HandleCloseAllPopups()
    {
        if (gameObject.activeInHierarchy) Hide();
    }
}
