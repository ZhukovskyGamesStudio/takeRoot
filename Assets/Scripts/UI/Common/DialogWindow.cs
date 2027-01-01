using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Окно: заголовок, текст и кнопки в ряд. Что делает кнопка, решает тот, кто его открыл
public class DialogWindow : MonoBehaviour {
    // Поля сверху и снизу текста и просвет между кнопками
    private const float Margins = 204f, ButtonGap = 20f, SideMargin = 60f, MinHeight = 320f, ButtonBottom = 66f, AsideMinHeight = 262f;

    // Левее ленты уведомлений и над инструментами
    private static readonly Vector2 AsidePlace = new(-530f, 140f);

    [SerializeField]
    private RectTransform _window;

    [SerializeField]
    private TextMeshProUGUI _title, _text;

    [SerializeField]
    private Button _button, _close;

    [SerializeField]
    private GameObject _shadow;

    [field: SerializeField]
    public Survival.QuestionPersonView Person { get; private set; }

    // По центру, игра под ним затемнена
    public void Show(Phrase title, Phrase text, params (Phrase label, Action onClick)[] buttons) => Fill(title, text, MinHeight, buttons);

    // Сбоку у ленты уведомлений: игре не мешает, закрыть можно без ответа
    public void ShowAside(Phrase title, Action onClose, params (Phrase label, Action onClick)[] buttons) {
        _shadow.SetActive(false);
        _close.gameObject.SetActive(true);
        _close.onClick.AddListener(() => onClose());
        _window.anchorMin = _window.anchorMax = _window.pivot = Vector2.right;
        _window.anchoredPosition = AsidePlace;
        Fill(title, string.Empty, AsideMinHeight, buttons);
    }

    private void Fill(Phrase title, Phrase text, float minHeight, (Phrase label, Action onClick)[] buttons) {
        string description = text.ToString();
        _title.text = title.ToString();
        _text.text = description;
        float step = ((RectTransform)_button.transform).sizeDelta.x + ButtonGap, width = Mathf.Max(_window.sizeDelta.x, step * buttons.Length + SideMargin);
        _text.rectTransform.sizeDelta = new Vector2(-SideMargin, _text.rectTransform.sizeDelta.y);
        float height = Mathf.Max(minHeight, _text.GetPreferredValues(description, width - SideMargin, 0f).y + Margins);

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
