using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

[RequireComponent(typeof(RectTransform), typeof(CanvasGroup))]
public class FloatingCombatText2 : MonoBehaviour
{
    // Manager will set this when creating
    [HideInInspector] public FloatingCombatTextManager2 Manager;

    [Header("Components")]
    [SerializeField] private TextMeshProUGUI textLabel;
    [SerializeField] private CanvasGroup canvasGroup;
    [Tooltip("Optional icon image inside prefab. If assigned at Setup, it will be shown.")]
    [SerializeField] private Image iconImage;

    [Header("Animation - generic")]
    [SerializeField] private AnimationCurve easePosition = null; // how the rise progresses (0..1)
    [SerializeField] private float popDuration = 0.18f; // unused specifically, left for fine tuning

    [Header("Randomization (pixels / degrees)")]
    [Tooltip("Max horizontal jitter in canvas pixels")]
    [SerializeField] private float randomXRange = 12f;
    [Tooltip("Max upward jitter in canvas pixels")]
    [SerializeField] private float randomYRange = 6f;
    [Tooltip("Max rotation in degrees applied randomly (-range..+range)")]
    [SerializeField] private float randomRotationRange = 8f;

    // Category-specific curves (defaults set to the shapes you provided)
    [Header("Damage curves")]
    [SerializeField] private AnimationCurve damageScaleCurve;
    [SerializeField] private AnimationCurve damageAlphaCurve;

    [Header("Heal curves")]
    [SerializeField] private AnimationCurve healScaleCurve;
    [SerializeField] private AnimationCurve healAlphaCurve;

    [Header("Buff curves")]
    [SerializeField] private AnimationCurve buffScaleCurve;
    [SerializeField] private AnimationCurve buffAlphaCurve;

    // follow support
    private Transform _followTarget = null;
    private float _followVerticalOffset = 0f;
    private Vector2 _initialJitter = Vector2.zero;

    private RectTransform _rt;
    private Vector2 _startAnchoredPos;
    private Coroutine animCoroutine;
    private FloatingTextCategory _category;

    private void Reset()
    {
        // default position curve (linear)
        if (easePosition == null)
            easePosition = new AnimationCurve(new Keyframe(0, 0), new Keyframe(1, 1));

        // DAMAGE defaults
        if (damageScaleCurve == null)
            damageScaleCurve = new AnimationCurve(
                new Keyframe(0f, 0.5f),
                new Keyframe(0.10f, 1.3f),
                new Keyframe(0.20f, 1.0f),
                new Keyframe(1f, 0.8f)
            );
        if (damageAlphaCurve == null)
            damageAlphaCurve = new AnimationCurve(
                new Keyframe(0f, 0f),
                new Keyframe(0.05f, 1f),
                new Keyframe(0.70f, 1f),
                new Keyframe(1f, 0f)
            );

        // HEAL defaults
        if (healScaleCurve == null)
            healScaleCurve = new AnimationCurve(
                new Keyframe(0f, 0.5f),
                new Keyframe(0.20f, 1.2f),
                new Keyframe(0.50f, 1.0f),
                new Keyframe(1f, 1f)
            );
        if (healAlphaCurve == null)
            healAlphaCurve = new AnimationCurve(
                new Keyframe(0f, 0f),
                new Keyframe(0.10f, 1f),
                new Keyframe(0.80f, 1f),
                new Keyframe(1f, 0f)
            );

        // BUFF defaults (pulsating)
        if (buffScaleCurve == null)
            buffScaleCurve = new AnimationCurve(
                new Keyframe(0f, 0.8f),
                new Keyframe(0.15f, 1.1f),
                new Keyframe(0.30f, 0.95f),
                new Keyframe(0.45f, 1.05f),
                new Keyframe(0.60f, 1.0f),
                new Keyframe(1f, 1f)
            );
        if (buffAlphaCurve == null)
            buffAlphaCurve = new AnimationCurve(
                new Keyframe(0f, 0f),
                new Keyframe(0.10f, 1f),
                new Keyframe(0.90f, 1f),
                new Keyframe(1f, 0f)
            );
    }

    private void Awake()
    {
        _rt = GetComponent<RectTransform>();
        if (canvasGroup == null) canvasGroup = GetComponent<CanvasGroup>();
        if (textLabel == null)
        {
            textLabel = GetComponentInChildren<TextMeshProUGUI>();
            if (textLabel == null)
                Debug.LogError("FloatingCombatText2: TextMeshProUGUI child not assigned or found.");
        }
    }

    /// <summary>
    /// Initialize and start animation.
    /// anchoredPosition is in canvas local space (RectTransform local coordinates)
    /// lifetime is seconds
    /// rise is pixels in canvas space to move upward during life
    /// optionalIcon - if provided and prefab has Image, will be shown
    /// category controls which curves/behaviour are used (Damage/Heal/Buff)
    /// </summary>
    public void Setup(Vector2 anchoredPosition, string text, Color color, float lifetime, float rise, Sprite optionalIcon = null, FloatingTextCategory category = FloatingTextCategory.Damage, Transform followTarget = null, float followVerticalOffset = float.NaN)
    {
        // stop existing animation
        if (animCoroutine != null) StopCoroutine(animCoroutine);

        _category = category;

        // set content
        textLabel.text = text;
        textLabel.color = color;

        // icon handling
        if (iconImage != null)
        {
            if (optionalIcon != null)
            {
                iconImage.sprite = optionalIcon;
                iconImage.enabled = true;
            }
            else
            {
                iconImage.enabled = false;
                iconImage.sprite = null;
            }
        }

        // ensure layout is recalculated so size doesn't shift after we set anchoredPosition
        Canvas.ForceUpdateCanvases();
        var parentRt = textLabel.rectTransform;
        UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(parentRt);

        // apply random jitter and rotation
        float jx = Random.Range(-randomXRange, randomXRange);
        float jy = Random.Range(0f, randomYRange); // small upward jitter
        float rot = Random.Range(-randomRotationRange, randomRotationRange);

        _initialJitter = new Vector2(jx, jy);
        _followTarget = followTarget;
        _followVerticalOffset = float.IsNaN(followVerticalOffset) ? 0f : followVerticalOffset;

        _rt.anchoredPosition = anchoredPosition + _initialJitter;
        _startAnchoredPos = _rt.anchoredPosition;

        // set initial rotation (z-axis)
        _rt.localEulerAngles = new Vector3(0f, 0f, rot);

        // initial scale & alpha depending on category (we'll animate via curves)
        _rt.localScale = Vector3.one * 0.8f;
        canvasGroup.alpha = 0f;

        // store parameters in fields used by coroutine
        _totalDuration = Mathf.Max(0.05f, lifetime);
        _finalRise = rise;

        animCoroutine = StartCoroutine(AnimateRoutine());
    }

    // internal anim parameters
    private float _totalDuration = 1f;
    private float _finalRise = 60f;

    private IEnumerator AnimateRoutine()
    {
        float t = 0f;

        while (t < _totalDuration)
        {
            t += Time.deltaTime;
            float normalized = Mathf.Clamp01(t / _totalDuration);

            // position progress (use general easePosition)
            float moveT = easePosition.Evaluate(normalized);

            // base position: either static start or follow target -> recompute each frame
            Vector2 basePos = _startAnchoredPos;

            if (_followTarget != null && Manager != null)
            {
                // try to compute current canvas local point for target's world center + offset
                Vector3 worldCenter;
                // use manager's public GetWorldCenter
                worldCenter = Manager.GetWorldCenter(_followTarget) + Vector3.up * _followVerticalOffset;

                Vector2 followLocal;
                if (Manager.WorldToCanvasLocalPoint(worldCenter, out followLocal))
                {
                    basePos = followLocal + _initialJitter;
                }
                // else: keep previous basePos (no change) — target maybe behind camera
            }

            _rt.anchoredPosition = basePos + Vector2.up * (_finalRise * moveT);

            // choose curves based on category
            float scale = 1f;
            float alpha = 1f;
            switch (_category)
            {
                case FloatingTextCategory.Damage:
                    scale = damageScaleCurve.Evaluate(normalized);
                    alpha = damageAlphaCurve.Evaluate(normalized);
                    break;
                case FloatingTextCategory.Heal:
                    scale = healScaleCurve.Evaluate(normalized);
                    alpha = healAlphaCurve.Evaluate(normalized);
                    break;
                case FloatingTextCategory.Buff:
                    scale = buffScaleCurve.Evaluate(normalized);
                    alpha = buffAlphaCurve.Evaluate(normalized);
                    break;
            }

            _rt.localScale = Vector3.one * scale;
            canvasGroup.alpha = alpha;

            yield return null;
        }

        // ensure final state
        _rt.anchoredPosition = _startAnchoredPos + Vector2.up * _finalRise;
        float finalScale = 1f;
        float finalAlpha = 0f;
        switch (_category)
        {
            case FloatingTextCategory.Damage:
                finalScale = damageScaleCurve.Evaluate(1f);
                finalAlpha = damageAlphaCurve.Evaluate(1f);
                break;
            case FloatingTextCategory.Heal:
                finalScale = healScaleCurve.Evaluate(1f);
                finalAlpha = healAlphaCurve.Evaluate(1f);
                break;
            case FloatingTextCategory.Buff:
                finalScale = buffScaleCurve.Evaluate(1f);
                finalAlpha = buffAlphaCurve.Evaluate(1f);
                break;
        }

        _rt.localScale = Vector3.one * finalScale;
        canvasGroup.alpha = finalAlpha;

        // cleanup followTarget reference
        _followTarget = null;

        // return to pool
        Manager?.ReturnToPool(this);
    }
}
