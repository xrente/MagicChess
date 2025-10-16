using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;

public class DeckSlot : MonoBehaviour, IPointerClickHandler
{
    [Header("UI")]
    public Image icon;
    public TextMeshProUGUI nameText;
    public Button clearButton;
    public Image backgroundImage; // для подсветки / мигания (привяжи Image фона)

    [HideInInspector] public PieceType slotType; // тип, за который отвечает слот
    private PieceDataSO assigned;
    private bool isWhite = true;

    public System.Action<DeckSlot> OnSlotClicked;

    private Coroutine flashCoroutine;
    private Color baseBackgroundColor = Color.white;

    private void Awake()
    {
        if (clearButton != null)
        {
            clearButton.onClick.RemoveAllListeners();
            // Пользователь нажал "Clear" — это намеренное действие, уведомляем менеджер
            clearButton.onClick.AddListener(() => ClearSlot(true));
        }

        if (backgroundImage == null)
        {
            backgroundImage = GetComponent<Image>();
        }

        if (backgroundImage != null)
            baseBackgroundColor = backgroundImage.color;
    }

    // Инициализация слота — передавать конкретный PieceType при создании
    public void Init(PieceType type, bool white)
    {
        slotType = type;
        isWhite = white;
        assigned = null;
        UpdateVisuals();
    }

    // Возвращает true если успешно назначено
    // notifyManager = true -> вызовет DeckManager.SetPieceFor(...) (продублирует в "рабочую" колоду)
    public bool AssignPiece(PieceDataSO piece, bool notifyManager = true)
    {
        // Если хотим очистить слот
        if (piece == null)
        {
            ClearSlot(notifyManager);
            return true;
        }

        // Проверка типа
        if (piece.pieceType != slotType)
        {
            // несовместимо показываем красный флэш
            PlayInvalidFeedback();
            return false;
        }

        // Совместимо — заменяем текущую фигуру на новую (перевыбор разрешён)
        assigned = piece;
        UpdateVisuals();

        // Авто-сохранение/обновление в DeckManager (если нужно)
        if (notifyManager && DeckManager.Instance != null)
        {
            // В DeckManager.SetPieceFor реализован параметр raiseEvent (по идеи),
            // но вызываем простой вариант — если в DeckManager добавлен optional параметр, вызов останется корректным.
            DeckManager.Instance.SetPieceFor(slotType, piece, isWhite);
        }

        return true;
    }

    public PieceDataSO GetAssigned() => assigned;

    // ClearSlot: notifyManager == true -> обновит DeckManager (удалит запись)
    public void ClearSlot(bool notifyManager = true)
    {
        assigned = null;
        UpdateVisuals();

        if (notifyManager && DeckManager.Instance != null)
        {
            DeckManager.Instance.SetPieceFor(slotType, null, isWhite);
        }
    }

    // Методы для визуального обновления только (не трогают DeckManager)
    public void SetVisualOnly(PieceDataSO piece)
    {
        assigned = piece;
        UpdateVisuals();
    }

    public void ClearVisualOnly()
    {
        assigned = null;
        UpdateVisuals();
    }

    // Унифицированный рендеринг слота
    private void UpdateVisuals()
    {
        if (icon != null)
        {
            if (assigned != null && assigned.icon != null)
            {
                icon.sprite = assigned.icon;
                icon.enabled = true;
            }
            else
            {
                icon.sprite = null;
                icon.enabled = false;
            }
        }

        if (nameText != null)
        {
            if (assigned != null)
            {
                nameText.text = string.IsNullOrEmpty(assigned.pieceName) ? assigned.name : assigned.pieceName;
            }
            else
            {
                nameText.text = "Empty";
            }
        }

        // При отсутствии выделений — используем базовый цвет
        if (backgroundImage != null)
        {
            backgroundImage.color = baseBackgroundColor;
        }
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        OnSlotClicked?.Invoke(this);
    }

    // подсветка при выборе слота
    public void Highlight(bool on)
    {
        if (backgroundImage != null)
        {
            if (!on)
            {
                // при снятии подсветки — отменяем любые флеши и ставим базовый цвет
                CancelFlash();
                backgroundImage.color = baseBackgroundColor;
            }
            else
            {
                backgroundImage.color = new Color(0.85f, 0.95f, 1f);
            }
        }
    }

    // краткое визуальное оповещение при невалидном назначении
    // public API — запустить флэш (если он ещё не запущен)
    public void PlayInvalidFeedback()
    {
        // если уже флешится — перезапустим
        if (flashCoroutine != null)
        {
            StopCoroutine(flashCoroutine);
            flashCoroutine = null;
        }
        flashCoroutine = StartCoroutine(InvalidFlash());
    }

    // Останавливает флэш (если он есть) и ставит стандартный цвет фона
    public void CancelFlash()
    {
        if (flashCoroutine != null)
        {
            StopCoroutine(flashCoroutine);
            flashCoroutine = null;
        }
        if (backgroundImage != null)
        {
            backgroundImage.color = baseBackgroundColor; // базовый цвет слота
        }
    }

    // корутина флеша
    private IEnumerator InvalidFlash()
    {
        if (backgroundImage == null) yield break;

        Color orig = backgroundImage.color;
        Color bad = Color.Lerp(Color.red, baseBackgroundColor, 0.25f);

        float t = 0f;
        float dur = 0.5f;
        // flash in
        while (t < dur / 2f)
        {
            t += Time.deltaTime;
            backgroundImage.color = Color.Lerp(orig, bad, t / (dur / 2f));
            yield return null;
        }
        // flash out
        t = 0f;
        while (t < dur / 2f)
        {
            t += Time.deltaTime;
            backgroundImage.color = Color.Lerp(bad, orig, t / (dur / 2f));
            yield return null;
        }

        backgroundImage.color = orig;
        flashCoroutine = null;
    }
}