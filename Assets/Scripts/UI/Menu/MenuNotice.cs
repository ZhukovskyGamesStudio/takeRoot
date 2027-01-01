using TMPro;
using UnityEngine;

// Строка вверху меню: подключаемся, не получилось, второй игрок вышел
public class MenuNotice {
    private const float ShowTime = 12f;

    // Почему игра закончилась: показать, когда меню загрузится
    private static string _pending;

    private readonly TextMeshProUGUI _text;
    private float _hideTime;

    public MenuNotice(TextMeshProUGUI text) {
        _text = text;
        _text.gameObject.SetActive(false);
        if (_pending != null) {
            Show(_pending);
            _pending = null;
        }
    }

    public static void ShowInMenu(string key) => _pending = key;

    // isLong — висит, пока не сменится другой строкой
    public void Show(string key, bool isLong = false) {
        _text.SetLocalized(key);
        _text.gameObject.SetActive(true);
        _hideTime = isLong ? float.MaxValue : Time.unscaledTime + ShowTime;
    }

    public void Hide() => _text.gameObject.SetActive(false);

    public void Update() {
        if (_text.gameObject.activeSelf && Time.unscaledTime > _hideTime) {
            Hide();
        }
    }
}
