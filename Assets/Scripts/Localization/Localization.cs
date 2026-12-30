using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Ключ перевода — сам русский текст: конфиги и префабы остаются на русском, таблица хранит английский
public static class Localization {
    private const string TablePath = "Configs/Localization/English";
    private const string SaveKey = "Language";

    private static Dictionary<string, string> _english;
    private static Language? _current;

    public static event Action OnLanguageChanged;

    public static Language Current => _current ??= LoadLanguage();

    // При отключённой перезагрузке домена статика переживает выход из игры
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset() {
        _english = null;
        _current = null;
        OnLanguageChanged = null;
    }

    public static void SetLanguage(Language language) {
        if (Current == language) {
            return;
        }

        _current = language;
        PlayerPrefs.SetInt(SaveKey, (int)language);
        PlayerPrefs.Save();
        OnLanguageChanged?.Invoke();
    }

    // Текст без перевода возвращается как есть: числа, коды и имена, которые дал игрок
    public static string Get(string key) {
        if (string.IsNullOrEmpty(key)) {
            return key;
        }

        if (Current == Language.Russian) {
            return ToFont(key);
        }

        _english ??= LoadTable();
        return _english.TryGetValue(key.Trim(), out string translation) ? ToFont(translation) : key;
    }

    // Строковые аргументы тоже переводятся: это названия построек, исследований и имена
    public static string Get(string key, params object[] args) {
        if (args == null || args.Length == 0) {
            return Get(key);
        }

        return string.Format(Get(key), args.Select(a => a is string text ? Get(text) : a).ToArray());
    }

    // В пиксельном шрифте нет ёлочек, тире и знака минуса: на экране вместо них оставалась пустота
    private static string ToFont(string text) => text.Replace('«', '"').Replace('»', '"').Replace('—', '-').Replace('−', '-');

    private static Language LoadLanguage() {
        if (PlayerPrefs.HasKey(SaveKey)) {
            return (Language)PlayerPrefs.GetInt(SaveKey);
        }

        return Application.systemLanguage == SystemLanguage.Russian ? Language.Russian : Language.English;
    }

    // Строка таблицы: русский текст, табуляция, английский. Перенос строки записывается как \n
    private static Dictionary<string, string> LoadTable() {
        Dictionary<string, string> table = new(StringComparer.OrdinalIgnoreCase);
        TextAsset asset = Resources.Load<TextAsset>(TablePath);
        if (asset == null) {
            Debug.LogError($"Localization table not found: {TablePath}");
            return table;
        }

        foreach (string line in asset.text.Split('\n')) {
            string[] parts = line.TrimEnd('\r').Split('\t');
            if (parts.Length == 2) {
                table[Unescape(parts[0])] = Unescape(parts[1]);
            }
        }

        return table;
    }

    private static string Unescape(string text) => text.Replace("\\n", "\n");
}
