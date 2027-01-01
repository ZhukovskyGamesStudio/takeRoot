using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Окно по центру: заголовок, текст и кнопки в ряд. Что делает кнопка, решает тот, кто его открыл
public class DialogWindow : MonoBehaviour {
    // Поля сверху и снизу текста и просвет между кнопками
    private const float Margins = 204f, ButtonGap = 20f, SideMargin = 60f, MinHeight = 320f, ButtonBottom = 66f;

    [SerializeField]
    private RectTransform _window;

    [SerializeField]
    private TextMeshProUGUI _title, _text;

    [SerializeField]
    private Button _button;

    public void Show(Phrase title, Phrase text, params (Phrase label, Action onClick)[] buttons) {
        string description = text.ToString();
        _title.text = title.ToString();
        _text.text = description;
        float step = ((RectTransform)_button.transform).sizeDelta.x + ButtonGap, width = Mathf.Max(_window.sizeDelta.x, step * buttons.Length + SideMargin);
        _text.rectTransform.sizeDelta = new Vector2(-SideMargin, _text.rectTransform.sizeDelta.y);
        float height = Mathf.Max(MinHeight, _text.GetPreferredValues(description, width - SideMargin, 0f).y + Margins);

        // Чётный размер: иначе рамка встаёт на полпикселя
        _window.sizeDelta = new Vector2(Mathf.Ceil(width / 2f) * 2f, Mathf.Ceil(height / 2f) * 2f);
        for (int i = 0; i < buttons.Length; i++) {
            (Phrase label, Action onClick) = buttons[i];
            Button button = i == 0 ? _button : Instantiate(_button, _button.transform.parent);
            button.onClick.AddListener(() => onClick());
            button.GetComponentInChildren<TextMeshProUGUI>().text = label.ToString();
            ((RectTransform)button.transform).anchoredPosition = new Vector2(Mathf.Round((i - (buttons.Length - 1) / 2f) * step), ButtonBottom - _window.sizeDelta.y / 2f);
        }
    }
}
