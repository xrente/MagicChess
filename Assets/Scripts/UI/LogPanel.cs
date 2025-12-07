using UnityEngine;
using TMPro;
using UnityEngine.UI;
using System.Linq;
using System;

public class LogPanel : MonoBehaviour
{
    [Header("References")]
    public TextMeshProUGUI textArea;         // либо сам LogText, либо child внутри Content
    public RectTransform contentRect;       // Content (если используешь один LogText, это может быть textArea.rectTransform)
    public ScrollRect scrollRect;
    public TMP_InputField searchField;       // поле поиска (опционально)
    public Button btnSave;
    public Button btnClear;

    [Header("Options")]
    public int maxDisplayedLines = 2000;

    private bool autoScroll = true;

    private void Start()
    {
        if (LoggerManager.Instance != null)
            LoggerManager.Instance.OnLogAdded.AddListener(OnLogAdded);

        if (btnSave != null) btnSave.onClick.AddListener(OnSaveClicked);
        if (btnClear != null) btnClear.onClick.AddListener(OnClearClicked);

        if (searchField != null)
            searchField.onValueChanged.AddListener(OnSearchChanged);

        // Попробуем автоматически найти scrollRect / content, если они не назначены.
        if (scrollRect == null)
            scrollRect = GetComponentInChildren<ScrollRect>();

        if (textArea == null && contentRect != null)
        {
            textArea = contentRect.GetComponentInChildren<TextMeshProUGUI>();
        }

        if (contentRect == null && textArea != null)
        {
            contentRect = textArea.rectTransform;
        }

        // убедимся, что scrollRect.content ссылается на contentRect
        if (scrollRect != null && contentRect != null)
            scrollRect.content = contentRect;

        // Подписываемся на скролл события, чтобы выключать автоскролл если пользователь листает
        if (scrollRect != null)
            scrollRect.onValueChanged.AddListener(OnScrollValueChanged);

        if (textArea != null)
            textArea.raycastTarget = false; // чтобы ScrollRect получал drag события
    }

    private void OnDestroy()
    {
        if (LoggerManager.Instance != null)
            LoggerManager.Instance.OnLogAdded.RemoveListener(OnLogAdded);

        if (btnSave != null) btnSave.onClick.RemoveListener(OnSaveClicked);
        if (btnClear != null) btnClear.onClick.RemoveListener(OnClearClicked);

        if (searchField != null)
            searchField.onValueChanged.RemoveListener(OnSearchChanged);

        if (scrollRect != null)
            scrollRect.onValueChanged.RemoveListener(OnScrollValueChanged);
    }

    private void OnLogAdded(string line)
    {
        // если есть фильтр — лучше перерисовать весь лог
        if (!string.IsNullOrEmpty(searchField?.text))
        {
            RefreshFromLogger();
            return;
        }

        AppendLine(line);
    }

    // После добавления строки — вызываем принудительный пересчёт layout и ставим прокрутку.
    // Используем корутину, чтобы Unity успела применить изменения в UI.
    private void AppendLine(string line)
    {
        if (textArea == null || scrollRect == null) return;

        textArea.text += line + "\n";

        // Обрезаем буфер
        var lines = textArea.text.Split('\n');
        if (lines.Length > maxDisplayedLines)
        {
            var tail = lines.Skip(lines.Length - maxDisplayedLines).ToArray();
            textArea.text = string.Join("\n", tail) + "\n";
        }

        // Принудительный пересчёт layout (важно!)
        Canvas.ForceUpdateCanvases();
        if (scrollRect.content != null)
            UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(scrollRect.content);

        // Прокрутиться в низ — делаем в следующем кадре чтобы UI успел пересчитать
        StartCoroutine(ScrollToBottomNextFrame());
    }

    private System.Collections.IEnumerator ScrollToBottomNextFrame()
    {
        yield return null; // ждем один кадр
        if (scrollRect == null) yield break;

        // verticalNormalizedPosition: 1 = top, 0 = bottom
        if (autoScroll)
        {
            scrollRect.verticalNormalizedPosition = 0f; // вниз
            Canvas.ForceUpdateCanvases();
            if (scrollRect.content != null)
                UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(scrollRect.content);
        }
    }


    private void OnSearchChanged(string s)
    {
        RefreshFromLogger();
    }

    public void RefreshFromLogger()
    {
        if (textArea == null || LoggerManager.Instance == null) return;

        var list = LoggerManager.Instance.GetLog(); // now returns List<string>
        string filter = searchField != null ? searchField.text : "";

        // Собираем текст, применяем фильтр
        var sb = new System.Text.StringBuilder();
        foreach (var line in list)
        {
            if (string.IsNullOrEmpty(filter) || line.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0)
                sb.AppendLine(line);
        }
        textArea.text = sb.ToString();

        Canvas.ForceUpdateCanvases();
        UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(contentRect);

        // Прокрутка вниз по умолчанию
        if (scrollRect != null)
            scrollRect.verticalNormalizedPosition = 0f;
    }

    private void OnScrollValueChanged(Vector2 val)
    {
        // val.y : 1 = top, 0 = bottom
        // если пользователь поднялся выше небольшого порога — выключаем автоскролл
        if (val.y > 0.02f) autoScroll = false;
        else autoScroll = true;
    }

    public void OnSaveClicked()
    {
        if (LoggerManager.Instance == null) return;
        string path = System.IO.Path.Combine(Application.persistentDataPath, "ai_log.txt");
        LoggerManager.Instance.SaveToFile(path);
        Debug.Log($"Log saved to: {path}");
    }

    public void OnClearClicked()
    {
        if (LoggerManager.Instance != null) LoggerManager.Instance.Clear();
        if (textArea != null) textArea.text = "";
    }
}
