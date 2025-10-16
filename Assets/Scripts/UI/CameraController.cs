using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// optional Input System
#if ENABLE_INPUT_SYSTEM && UNITY_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class CameraController : MonoBehaviour
{
    [Header("Настройки автоповорота")]
    public bool autoRotate = true;

    [Tooltip("Центр доски для вращения")]
    public Transform boardCenter;

    [Tooltip("Кнопка переключения хода")]
    public Button endTurnButton;

    [Tooltip("Угол поворота между сторонами (обычно 180°)")]
    public float rotationAngle = -180f;

    [Tooltip("Время плавного перехода (сек)")]
    public float transitionTime = 0.5f;

    // --- Zoom settings ---
    [Header("Zoom (колесо мыши)")]
    [Tooltip("Минимальная дистанция камеры до центра")]
    public float minDistance = 4f;
    [Tooltip("Максимальная дистанция камеры до центра")]
    public float maxDistance = 20f;
    [Tooltip("Чувствительность колеса мыши")]
    public float zoomSpeed = 6f;
    [Tooltip("Время сглаживания зума (меньше = быстрее)")]
    public float zoomSmoothTime = 0.08f;
    [Tooltip("Разрешить ли зум во время поворота камеры")]
    public bool allowZoomWhileRotating = true;

    // --- Board panning settings ---
    [Header("Board panning (WASD / arrows)")]
    [Tooltip("Включить перемещение boardCenter клавишами WASD/стрелками")]
    public bool enableBoardPanning = true;
    [Tooltip("Скорость перемещения boardCenter (юниты/сек)")]
    public float panSpeed = 6f;
    [Tooltip("Сглаживание перемещения boardCenter (меньше = быстрее)")]
    public float panSmoothTime = 0.08f;
    [Tooltip("Клавиша для сброса boardCenter на начальную позицию")]
    public KeyCode resetKey = KeyCode.R;

    private bool isMoving = false;
    private bool isWhiteView = true; // текущая сторона

    // Новое событие: подписываемся чтобы знать, когда поворот завершён
    public UnityEvent OnRotationEnd = new UnityEvent();

    // Internal zoom state
    private float desiredDistance;
    private float currentDistance;
    private float zoomVelocity = 0f;

    // Direction/origin state for rotation handling
    private Vector3 baseDirection; // направление для "white view"
    private float currentAngle = 0f; // interpolated angle during rotation (deg)

    // Board pan internals
    private Vector3 initialBoardCenterPos;
    private Vector3 desiredBoardCenterPos;
    private Vector3 panVelocity = Vector3.zero;

    private void Start()
    {
        if (boardCenter == null)
        {
            Debug.LogError("CameraController: boardCenter not assigned.");
            return;
        }

        if (TurnManager.Instance != null)
        {
            TurnManager.Instance.OnTurnChanged.AddListener(RotateToSide);
        }

        // init distances and directions
        Vector3 offset = transform.position - boardCenter.position;
        currentDistance = offset.magnitude;
        desiredDistance = Mathf.Clamp(currentDistance, minDistance, maxDistance);
        if (currentDistance <= 0.001f) currentDistance = desiredDistance = Mathf.Clamp(10f, minDistance, maxDistance);

        baseDirection = offset.normalized;
        currentAngle = 0f;

        // board center panning init
        initialBoardCenterPos = boardCenter.position;
        desiredBoardCenterPos = initialBoardCenterPos;
    }

    private void Update()
    {
        if (boardCenter == null) return;

        // ---- handle input for panning (WASD / arrows) ----
        if (enableBoardPanning)
        {
            Vector2 panInput = Vector2.zero;

            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) panInput.x -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) panInput.x += 1f;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) panInput.y += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) panInput.y -= 1f;

                if (kb.rKey.wasPressedThisFrame)
                {
                    desiredBoardCenterPos = initialBoardCenterPos;
                }
            }

            if (panInput.sqrMagnitude > 0f)
            {
                Vector3 camRight = Vector3.ProjectOnPlane(transform.right, Vector3.up).normalized;
                Vector3 camForward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
                Vector3 move = (camRight * panInput.x + camForward * panInput.y) * panSpeed * Time.deltaTime;
                desiredBoardCenterPos += move;
            }

            // smooth move boardCenter
            boardCenter.position = Vector3.SmoothDamp(boardCenter.position, desiredBoardCenterPos, ref panVelocity, panSmoothTime);
        }

        // ---- handle zoom (mouse wheel) using new Input System ----
        float scroll = 0f;
        if (Mouse.current != null)
        {
            scroll = Mouse.current.scroll.ReadValue().y / 120f;
        }

        if (Mathf.Abs(scroll) > Mathf.Epsilon)
        {
            if (allowZoomWhileRotating || !isMoving)
            {
                desiredDistance = Mathf.Clamp(desiredDistance - scroll * zoomSpeed, minDistance, maxDistance);
            }
        }

        // smooth zoom
        currentDistance = Mathf.SmoothDamp(currentDistance, desiredDistance, ref zoomVelocity, zoomSmoothTime);

        // update camera position if not rotating (rotate coroutine also uses currentDistance)
        if (!isMoving)
        {
            Vector3 rotatedDir = Quaternion.Euler(0f, currentAngle, 0f) * baseDirection;
            transform.position = boardCenter.position + rotatedDir * currentDistance;
            transform.rotation = Quaternion.LookRotation(boardCenter.position - transform.position, Vector3.up);
        }
    }

    private void RotateToSide(bool toWhite)
    {
        // If autoRotate disabled, still notify subscribers next frame
        if (!autoRotate)
        {
            StartCoroutine(NotifyRotationEndNextFrame());
            return;
        }

        if (isMoving) return;

        // start rotation coroutine that interpolates currentAngle to target angle
        StartCoroutine(RotateAroundBoard(toWhite));
        isWhiteView = toWhite;
    }

    private IEnumerator NotifyRotationEndNextFrame()
    {
        yield return null;
        OnRotationEnd?.Invoke();
    }

    private IEnumerator RotateAroundBoard(bool toWhite)
    {
        isMoving = true;

        float elapsed = 0f;
        float startAngle = currentAngle;
        float targetAngle = currentAngle + rotationAngle;

        endTurnButton.interactable = false;

        while (elapsed < transitionTime)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / transitionTime);

            currentAngle = Mathf.Lerp(startAngle, targetAngle, t);

            Vector3 rotatedDir = Quaternion.Euler(0f, currentAngle, 0f) * baseDirection;
            transform.position = boardCenter.position + rotatedDir * currentDistance;
            transform.rotation = Quaternion.LookRotation(boardCenter.position - transform.position, Vector3.up);

            yield return null;
        }

        currentAngle = targetAngle;
        Vector3 finalDir = Quaternion.Euler(0f, currentAngle, 0f) * baseDirection;
        transform.position = boardCenter.position + finalDir * currentDistance;
        transform.rotation = Quaternion.LookRotation(boardCenter.position - transform.position, Vector3.up);

        isMoving = false;
        endTurnButton.interactable = true;

        OnRotationEnd?.Invoke();
    }

    public bool IsCameraMoving()
    {
        return isMoving;
    }

    public bool IsWhiteView()
    {
        return isWhiteView;
    }

    // публичный сброс центра (может пригодиться из других скриптов)
    public void ResetBoardCenterToInitial()
    {
        desiredBoardCenterPos = initialBoardCenterPos;
    }
}
