using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class HealthBar : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Image fillImage;
    [SerializeField] private TextMeshProUGUI hpText;

    [Header("Armor visuals (groups contain frame + fill + text)")]
    [Tooltip("Если у тебя в префабе есть общий GameObject для физической полоски (рамка+fill+text) — подставь его сюда")]
    [SerializeField] private GameObject physicalArmorGroup;
    [SerializeField] private Image physicalArmorFill;
    [SerializeField] private TextMeshProUGUI physicalArmorText;

    [Tooltip("Если у тебя в префабе есть общий GameObject для магической полоски (рамка+fill+text) — подставь его сюда")]
    [SerializeField] private GameObject magicalArmorGroup;
    [SerializeField] private Image magicalArmorFill;
    [SerializeField] private TextMeshProUGUI magicalArmorText;

    [SerializeField] private RectTransform armorContainer;

    [Header("Behaviour")]
    [Tooltip("Автоматически показывать healthbar, если есть броня (phys или mag). Отключи, если хочешь контролировать показ вручную)")]
    [SerializeField] private bool autoShowWhenArmorPresent = true;

    [Header("Positioning")]
    [SerializeField] private Vector3 globalOffset = new Vector3(0, 2f, 0);
    [SerializeField] private bool faceCamera = true;

    private Vector3 individualOffset;
    private Transform target;
    private Camera cam;
    private int currentHP;
    private int maxHP = 1;

    private int visualsPhysicalCur = 0;
    private int visualsPhysicalMax = 0;
    private int visualsMagicalCur = 0;
    private int visualsMagicalMax = 0;

    private void Awake()
    {
        AutoAssignIfNull();

        // Гарантированно скрываем группы броней по умолчанию (чтобы не было всегда видимой рамки)
        if (physicalArmorGroup != null) physicalArmorGroup.SetActive(false);
        if (magicalArmorGroup != null) magicalArmorGroup.SetActive(false);

        cam = Camera.main;
    }

    private void AutoAssignIfNull()
    {
        // Попытка подстановки стандартных компонентов, если не заданы вручную
        if (fillImage == null)
        {
            // Находим первый Image в children, который НЕ является armor fill (heuristic)
            var imgs = GetComponentsInChildren<Image>(true);
            foreach (var i in imgs)
            {
                if (i == GetComponent<Image>()) continue;
                // предположим, что главный fillImage - тот, который имеет имя "HPFill" или похожее
                if (i.name.ToLower().Contains("hp") || i.name.ToLower().Contains("fill"))
                {
                    fillImage = i;
                    break;
                }
            }
        }

        if (hpText == null)
        {
            var tmps = GetComponentsInChildren<TextMeshProUGUI>(true);
            foreach (var t in tmps)
            {
                if (t.name.ToLower().Contains("hp"))
                {
                    hpText = t;
                    break;
                }
            }
        }

        // Если группа не задана, попробуем взять parent от конкретного fill'а
        if (physicalArmorGroup == null && physicalArmorFill != null)
            physicalArmorGroup = physicalArmorFill.transform.parent?.gameObject;

        if (magicalArmorGroup == null && magicalArmorFill != null)
            magicalArmorGroup = magicalArmorFill.transform.parent?.gameObject;

        // Попробуем найти по именам (удобно, если ты делал префаб с именами)
        if (physicalArmorGroup == null)
        {
            var t = transform.Find("PhysicalArmorGroup") ?? transform.Find("PABar") ?? transform.Find("PhysicalArmor");
            if (t != null) physicalArmorGroup = t.gameObject;
        }

        if (magicalArmorGroup == null)
        {
            var t = transform.Find("MagicalArmorGroup") ?? transform.Find("MABar") ?? transform.Find("MagicalArmor");
            if (t != null) magicalArmorGroup = t.gameObject;
        }

        // Если нет fill'ов, попытка найти внутри групп
        if (physicalArmorFill == null && physicalArmorGroup != null)
            physicalArmorFill = physicalArmorGroup.GetComponentInChildren<Image>(true);

        if (magicalArmorFill == null && magicalArmorGroup != null)
            magicalArmorFill = magicalArmorGroup.GetComponentInChildren<Image>(true);

        // Attempt to find text objects by name
        if (physicalArmorText == null && physicalArmorGroup != null)
        {
            var t = physicalArmorGroup.transform.Find("PhysicalArmorText") ?? physicalArmorGroup.transform.Find("PA_Text");
            if (t != null) physicalArmorText = t.GetComponent<TextMeshProUGUI>();
        }

        if (magicalArmorText == null && magicalArmorGroup != null)
        {
            var t = magicalArmorGroup.transform.Find("MagicalArmorText") ?? magicalArmorGroup.transform.Find("MA_Text");
            if (t != null) magicalArmorText = t.GetComponent<TextMeshProUGUI>();
        }
    }

    // Совместимость:
    public void Init(Transform targetTransform) => AttachTo(targetTransform, globalOffset);
    public void Init(Transform targetTransform, Vector3 worldOffset) => AttachTo(targetTransform, worldOffset);
    public void UpdateHealth(int current, int max) => SetHP(current, max);

    public void AttachTo(Transform target, Vector3 individualOffset)
    {
        this.target = target;
        this.individualOffset = individualOffset;
        if (cam == null) cam = Camera.main;
        RefreshVisual();
    }

    public void SetMaxHP(int max)
    {
        maxHP = Mathf.Max(1, max);
        currentHP = Mathf.Clamp(currentHP, 0, maxHP);
        RefreshVisual();
    }

    public void SetHP(int current, int max, int physicalArmorCurrent = 0, int physicalArmorMax = 0, int magicalArmorCurrent = 0, int magicalArmorMax = 0)
    {
        maxHP = Mathf.Max(1, max);
        currentHP = Mathf.Clamp(current, 0, maxHP);

        visualsPhysicalCur = Mathf.Max(0, physicalArmorCurrent);
        visualsPhysicalMax = Mathf.Max(0, physicalArmorMax);
        visualsMagicalCur = Mathf.Max(0, magicalArmorCurrent);
        visualsMagicalMax = Mathf.Max(0, magicalArmorMax);

        RefreshVisual();
    }

    public void Show() => gameObject.SetActive(true);
    public void Hide() => gameObject.SetActive(false);

    private void OnEnable()
    {
        if (cam == null) cam = Camera.main;
        RefreshVisual();
    }

    private void LateUpdate()
    {
        if (target == null) return;

        transform.position = target.position + globalOffset + individualOffset;

        if (faceCamera && cam != null)
        {
            transform.LookAt(
                transform.position + cam.transform.rotation * Vector3.forward,
                cam.transform.rotation * Vector3.up
            );
        }
    }

    private void RefreshVisual()
    {
        // HP
        if (fillImage != null)
            fillImage.fillAmount = (float)currentHP / Mathf.Max(1, maxHP);

        if (hpText != null)
            hpText.text = $"{currentHP} / {maxHP}";

        // PHYSICAL ARMOR: включаем/выключаем группу целиком
        if (physicalArmorGroup != null)
        {
            bool showPhysical = visualsPhysicalCur > 0;
            physicalArmorGroup.SetActive(showPhysical);
            if (showPhysical && physicalArmorFill != null)
            {
                float physFill = visualsPhysicalMax > 0 ? (float)visualsPhysicalCur / visualsPhysicalMax : 1f;
                physicalArmorFill.fillAmount = Mathf.Clamp01(physFill);
            }
        }
        else if (physicalArmorFill != null)
        {
            // fallback — если нет группы, управляем только fill (как раньше)
            bool showPhysical = visualsPhysicalCur > 0;
            physicalArmorFill.gameObject.SetActive(showPhysical);
            if (showPhysical)
            {
                float physFill = visualsPhysicalMax > 0 ? (float)visualsPhysicalCur / visualsPhysicalMax : 1f;
                physicalArmorFill.fillAmount = Mathf.Clamp01(physFill);
            }
        }

        if (physicalArmorText != null)
        {
            if (visualsPhysicalCur > 0)
            {
                physicalArmorText.gameObject.SetActive(true);
                physicalArmorText.text = visualsPhysicalMax > 0 ? $"{visualsPhysicalCur} / {visualsPhysicalMax}" : $"{visualsPhysicalCur}";
            }
            else if (physicalArmorText.gameObject.activeSelf)
            {
                physicalArmorText.gameObject.SetActive(false);
            }
        }

        // MAGICAL ARMOR group / fallback
        if (magicalArmorGroup != null)
        {
            bool showMagical = visualsMagicalCur > 0;
            magicalArmorGroup.SetActive(showMagical);
            if (showMagical && magicalArmorFill != null)
            {
                float magFill = visualsMagicalMax > 0 ? (float)visualsMagicalCur / visualsMagicalMax : 1f;
                magicalArmorFill.fillAmount = Mathf.Clamp01(magFill);
            }
        }
        else if (magicalArmorFill != null)
        {
            bool showMagical = visualsMagicalCur > 0;
            magicalArmorFill.gameObject.SetActive(showMagical);
            if (showMagical)
            {
                float magFill = visualsMagicalMax > 0 ? (float)visualsMagicalCur / visualsMagicalMax : 1f;
                magicalArmorFill.fillAmount = Mathf.Clamp01(magFill);
            }
        }

        if (magicalArmorText != null)
        {
            if (visualsMagicalCur > 0)
            {
                magicalArmorText.gameObject.SetActive(true);
                magicalArmorText.text = visualsMagicalMax > 0 ? $"{visualsMagicalCur} / {visualsMagicalMax}" : $"{visualsMagicalCur}";
            }
            else if (magicalArmorText.gameObject.activeSelf)
            {
                magicalArmorText.gameObject.SetActive(false);
            }
        }

        // === Автосмещение бронеполосок ===
        if (armorContainer != null)
        {
            // Сначала очищаем порядок (убираем неактивные)
            if (physicalArmorGroup != null && physicalArmorGroup.activeSelf)
                physicalArmorGroup.transform.SetAsLastSibling();
            if (magicalArmorGroup != null && magicalArmorGroup.activeSelf)
                magicalArmorGroup.transform.SetAsLastSibling();

            // Теперь сортируем: хотим чтобы всегда снизу шла "первая появившаяся"
            // Для простоты: физическая ниже, магическая выше
            if (physicalArmorGroup != null && physicalArmorGroup.activeSelf &&
                magicalArmorGroup != null && magicalArmorGroup.activeSelf)
            {
                // физическая вниз, магическая над ней
                magicalArmorGroup.transform.SetSiblingIndex(0);
                physicalArmorGroup.transform.SetSiblingIndex(1);
            }
            else if (magicalArmorGroup != null && magicalArmorGroup.activeSelf)
            {
                // только магическая ставим её вниз
                magicalArmorGroup.transform.SetSiblingIndex(0);
            }
            else if (physicalArmorGroup != null && physicalArmorGroup.activeSelf)
            {
                // только физическая ставим её вниз
                physicalArmorGroup.transform.SetSiblingIndex(0);
            }
        }

        // Авто-показ healthbar, если есть броня и включена опция
        if (autoShowWhenArmorPresent && (visualsPhysicalCur > 0 || visualsMagicalCur > 0))
        {
            if (!gameObject.activeSelf) Show();
        }
        else if (autoShowWhenArmorPresent && visualsPhysicalCur == 0 && visualsMagicalCur == 0)
        {
            // Если хотел бы, чтобы healthbar прятался при отсутствии брони — раскомментируй следующую строку.
            //Hide();
        }
    }
}
