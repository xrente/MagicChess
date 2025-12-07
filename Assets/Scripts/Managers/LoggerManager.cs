using UnityEngine;
using System.Collections.Generic;
using UnityEngine.Events;
using System.Text;

public enum LogLevel { Info, Action, Decision, Warn, Error }

public class LogEntry
{
    public LogLevel level;
    public string unit;      // e.g. "Pawn_1"
    public string shortMsg;  // короткая однострочная сводка
    public string detail;    // более длинное описание (опционально)
    public System.DateTime time;
    public int repeat = 1;   // количество повторов
}

public class LoggerManager : MonoBehaviour
{
    public static LoggerManager Instance;
    public int maxMessages = 1000;
    public UnityEvent<string> OnLogAdded; // UI получает уже форматированную строку

    private List<LogEntry> entries = new List<LogEntry>();

    void Awake()
    {
        if (Instance != null && Instance != this) Destroy(gameObject);
        else { Instance = this; DontDestroyOnLoad(gameObject); }

        if (OnLogAdded == null) OnLogAdded = new UnityEvent<string>();
    }

    // Универсальная запись
    public void Log(LogLevel level, string unit, string shortMsg, string detail = null)
    {
        var now = System.DateTime.Now;
        // Попробуем схлопнуть с предыдущей записью (если точно такая же shortMsg и unit и level)
        if (entries.Count > 0)
        {
            var last = entries[entries.Count - 1];
            if (last.level == level && last.unit == unit && last.shortMsg == shortMsg)
            {
                last.repeat++;
                UpdateUiForEntry(last); // обновляем UI (показываем ×N)
                return;
            }
        }

        var e = new LogEntry { level = level, unit = unit, shortMsg = shortMsg, detail = detail, time = now, repeat = 1 };
        entries.Add(e);
        if (entries.Count > maxMessages) entries.RemoveAt(0);

        // Форматируем компактную строку и отправляем в консоль/UI
        string formatted = FormatCompact(e);
        Debug.Log(formatted);
        OnLogAdded.Invoke(formatted);
    }

    // Утилиты для конкретных уровней
    public void LogInfo(string msg, string unit = null) => Log(LogLevel.Info, unit, msg);
    public void LogAction(string msg, string unit = null) => Log(LogLevel.Action, unit, msg);
    public void LogDecision(string msg, string unit = null, string detail = null) => Log(LogLevel.Decision, unit, msg, detail);
    public void LogWarning(string msg, string unit = null) => Log(LogLevel.Warn, unit, msg);
    public void LogError(string msg, string unit = null) => Log(LogLevel.Error, unit, msg);

    private string FormatCompact(LogEntry e)
    {
        // Пример: [12:03:12][A] Pawn_1: attack Enemy_2 (×3)
        var sb = new StringBuilder();
        sb.Append($"[{e.time:HH:mm:ss}]");
        sb.Append($"[{LevelTag(e.level)}] ");
        if (!string.IsNullOrEmpty(e.unit)) sb.Append($"{e.unit}: ");
        sb.Append(e.shortMsg);
        if (e.repeat > 1) sb.Append($" ×{e.repeat}");
        // не добавляем detail — он доступен отдельно
        return sb.ToString();
    }

    private string LevelTag(LogLevel l)
    {
        // Короткий тэг + цвет
        switch (l)
        {
            case LogLevel.Info: return "<color=grey>I</color>";
            case LogLevel.Action: return "<color=red>A</color>";
            case LogLevel.Decision: return "<color=blue>D</color>";
            case LogLevel.Warn: return "<color=orange>W</color>";
            case LogLevel.Error: return "<color=magenta>E</color>";
        }
        return "I";
    }

    // Обновляем ui-строку для изменившегося e (повтор увеличился)
    private void UpdateUiForEntry(LogEntry e)
    {
        OnLogAdded.Invoke(FormatCompact(e));
    }

    // Получить все записи (для экспорта)
    public List<LogEntry> GetEntries() => new List<LogEntry>(entries);

    // Сохранить в файл (полный лог)
    public void SaveToFile(string path)
    {
        var sb = new StringBuilder();
        foreach (var e in entries)
        {
            sb.AppendLine($"{e.time:yyyy-MM-dd HH:mm:ss}\t{e.level}\t{e.unit}\t{e.shortMsg}\t{e.repeat}");
            if (!string.IsNullOrEmpty(e.detail)) sb.AppendLine($"\tDETAIL: {e.detail}");
        }
        System.IO.File.WriteAllText(path, sb.ToString());
        LogInfo($"Saved log to {path}");
    }

    public void Clear() { entries.Clear(); OnLogAdded.Invoke("[LOG CLEARED]"); }

    // Для обратной совместимости с LogPanel
    public List<string> GetLog()
    {
        List<string> list = new List<string>();

        foreach (var e in entries)
        {
            list.Add(FormatCompact(e));
        }

        return list;
    }
}
