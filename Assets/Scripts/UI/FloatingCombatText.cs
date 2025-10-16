using System.Collections;
using UnityEngine;
using TMPro;
using UnityEngine.UI;

public class FloatingCombatText : MonoBehaviour
{
    [Header("Visuals")]
    [SerializeField] private TextMeshProUGUI textMesh;
    [SerializeField] private Image iconImage;

    [Header("Motion")]
    [SerializeField] private float floatSpeed = 1f;    // world units per second (vertical)
    [SerializeField] private float lifetime = 1f;

    // runtime/cached
    private AnimationCurve scaleCurve;
    private AnimationCurve alphaCurve;

    private Camera mainCam;

    private RectTransform rectTransform;
    private bool isUI = false;

    // world position that we advance each frame (same for UI and world prefabs)
    private Vector3 worldPosition;

    // random offset applied in world space (kept for deterministic motion)
    private Vector3 randomOffset = Vector3.zero;
    private Quaternion randomRotation = Quaternion.identity;

    // --- CACHED CANVAS INFO (for UI) ---
    private Canvas parentCanvas;             // passed from manager (or discovered once)
    private RectTransform parentCanvasRect;  // cached rect
    private Camera canvasCamera;             // null for ScreenSpaceOverlay, worldCamera for ScreenSpaceCamera

    private float timer = 0f;

    // Public Init: manager should pass parentCanvas and the camera used for conversion (or null)
    public void Init(string text, Color color, Sprite icon = null,
                     float randomAngle = 20f, Vector3 randomPosOffset = default,
                     AnimationCurve scaleOverTime = null, AnimationCurve alphaOverTime = null,
                     Vector3 initialWorldPos = default,
                     Canvas passedCanvas = null, Camera passedCanvasCamera = null)
    {
        mainCam = Camera.main;

        // curves fallback
        scaleCurve = scaleOverTime ?? AnimationCurve.Linear(0, 1, 1, 1);
        alphaCurve = alphaOverTime ?? AnimationCurve.Linear(0, 1, 1, 0);

        // visuals
        if (textMesh != null) textMesh.text = text;
        if (iconImage != null)
        {
            if (icon != null) { iconImage.sprite = icon; iconImage.gameObject.SetActive(true); }
            else { iconImage.gameObject.SetActive(false); }
        }

        randomOffset = randomPosOffset;
        randomRotation = Quaternion.Euler(
            Random.Range(-randomAngle, randomAngle),
            Random.Range(-randomAngle, randomAngle),
            0f
        );

        worldPosition = initialWorldPos;

        rectTransform = GetComponent<RectTransform>();
        isUI = rectTransform != null;

        // Cache canvas info (prefer passed values; fallback to parent search once)
        if (isUI)
        {
            parentCanvas = passedCanvas != null ? passedCanvas : GetComponentInParent<Canvas>();
            parentCanvasRect = parentCanvas != null ? parentCanvas.GetComponent<RectTransform>() : null;

            if (rectTransform != null)
            {
                // If manager already set anchoredPosition (non-zero) we skip recalculation.
                // This avoids overwriting the already computed localRand from manager.
                if (passedCanvas == null) // no canvas passed -> we'll compute from worldPos
                {
                    // Определяем корректную камеру для конверсии (null для Overlay, worldCamera для ScreenSpaceCamera)
                    Camera camForConversion = passedCanvasCamera != null ? passedCanvasCamera
                                             : (parentCanvas != null && parentCanvas.renderMode == RenderMode.ScreenSpaceCamera ? parentCanvas.worldCamera : null);

                    Vector2 screenPoint = RectTransformUtility.WorldToScreenPoint(camForConversion, worldPosition);
                    if (RectTransformUtility.ScreenPointToLocalPointInRectangle(parentCanvasRect, screenPoint, camForConversion, out Vector2 localPoint))
                    {
                        rectTransform.anchoredPosition = localPoint;
                    }
                    else
                    {
                        // fallback: try to set world position, но в большинстве случаев anchoredPosition уже сработал
                        rectTransform.position = screenPoint;
                    }
                }
                // If passedCanvas != null, manager likely already set anchoredPosition -> do nothing here.
            }

            if (passedCanvasCamera != null)
                canvasCamera = passedCanvasCamera;
            else if (parentCanvas != null)
                canvasCamera = parentCanvas.renderMode == RenderMode.ScreenSpaceCamera ? parentCanvas.worldCamera : null;
            else
                canvasCamera = null;

            // Ensure pivot centered for predictable anchoredPosition mapping
            if (rectTransform != null && rectTransform.pivot != new Vector2(0.5f, 0.5f))
                rectTransform.pivot = new Vector2(0.5f, 0.5f);

            // Set initial anchoredPosition using the same conversion Update will use
            if (parentCanvasRect != null)
            {
                Vector2 screenPoint = RectTransformUtility.WorldToScreenPoint(canvasCamera, worldPosition);
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(parentCanvasRect, screenPoint, canvasCamera, out Vector2 localPoint))
                {
                    rectTransform.anchoredPosition = localPoint;
                }
                else
                {
                    rectTransform.position = screenPoint;
                }
            }
        }
        else
        {
            // world-space object: position + face camera
            transform.position = worldPosition;
            if (mainCam != null)
            {
                Quaternion lookRotation = Quaternion.LookRotation(transform.position - mainCam.transform.position);
                transform.rotation = lookRotation * randomRotation;
            }
            else transform.rotation = randomRotation;
        }

        // start visuals
        timer = 0f;
        float startAlpha = alphaCurve.Evaluate(0f);
        float startScale = scaleCurve.Evaluate(0f);

        if (textMesh != null)
        {
            Color c = textMesh.color;
            c.r = color.r; c.g = color.g; c.b = color.b; c.a = startAlpha;
            textMesh.color = c;
        }
        if (iconImage != null)
        {
            Color ic = iconImage.color;
            ic.a = startAlpha;
            iconImage.color = ic;
        }

        transform.localScale = Vector3.one * startScale;
    }

    void Update()
    {
        if (mainCam == null) mainCam = Camera.main;

        float dt = Time.deltaTime;
        worldPosition += Vector3.up * floatSpeed * dt;

        if (isUI)
        {
            // Ensure cached canvas still present (don't re-resolve camera to Camera.main for overlay)
            if (parentCanvas == null) parentCanvas = GetComponentInParent<Canvas>();
            if (parentCanvasRect == null && parentCanvas != null) parentCanvasRect = parentCanvas.GetComponent<RectTransform>();
            if (canvasCamera == null && parentCanvas != null)
            {
                canvasCamera = parentCanvas.renderMode == RenderMode.ScreenSpaceCamera ? parentCanvas.worldCamera : null;
            }

            if (parentCanvasRect != null)
            {
                Vector2 screenPoint = RectTransformUtility.WorldToScreenPoint(canvasCamera, worldPosition);
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(parentCanvasRect, screenPoint, canvasCamera, out Vector2 localPoint))
                {
                    rectTransform.anchoredPosition = localPoint;
                }
                else
                {
                    rectTransform.position = screenPoint;
                }
            }
        }
        else
        {
            if (mainCam != null)
            {
                Quaternion lookRotation = Quaternion.LookRotation(worldPosition - mainCam.transform.position);
                transform.rotation = lookRotation * randomRotation;
            }
            transform.position = worldPosition;
        }

        timer += dt;
        float t = Mathf.Clamp01(timer / lifetime);

        float alpha = alphaCurve.Evaluate(t);
        if (textMesh != null)
        {
            Color c = textMesh.color;
            c.a = alpha;
            textMesh.color = c;
        }
        if (iconImage != null)
        {
            Color ic = iconImage.color;
            ic.a = alpha;
            iconImage.color = ic;
        }

        float scale = scaleCurve.Evaluate(t);
        transform.localScale = Vector3.one * scale;

        if (timer >= lifetime)
            Destroy(gameObject);
    }
}
