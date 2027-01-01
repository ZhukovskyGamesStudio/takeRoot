using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Survival {
    public class SurvivalDialogView : MonoBehaviour {
        // Поля сверху и снизу текста и просвет между кнопками
        private const float Margins = 204f, ButtonGap = 20f, SideMargin = 60f, MinHeight = 320f, ButtonBottom = 66f;

        // Строка про выбор второго игрока между текстом и кнопками
        private const float StatusHeight = 32f, StatusBottom = 112f;

        [SerializeField]
        private RectTransform _window;

        [SerializeField]
        private TextMeshProUGUI _title, _text;

        [SerializeField]
        private Button _button;

        private readonly List<Button> _buttons = new();
        private TextMeshProUGUI _status;

        public void Show(SurvivalDialog dialog, bool isTogether, Action<int> onAnswer) {
            string description = dialog.Text.ToString();
            _title.text = dialog.Title.ToString();
            _text.text = description;
            int count = dialog.Answers.Length;
            float step = ((RectTransform)_button.transform).sizeDelta.x + ButtonGap, width = Mathf.Max(_window.sizeDelta.x, step * count + SideMargin);
            float margins = Margins;
            if (isTogether) {
                CreateStatus();
                margins += StatusHeight;
                _text.rectTransform.anchoredPosition += new Vector2(0f, StatusHeight / 2f);
            }

            _text.rectTransform.sizeDelta = new Vector2(-SideMargin, _text.rectTransform.sizeDelta.y - (margins - Margins));
            float height = Mathf.Max(MinHeight, _text.GetPreferredValues(description, width - SideMargin, 0f).y + margins);

            // Чётный размер: иначе рамка встаёт на полпикселя
            _window.sizeDelta = new Vector2(Mathf.Ceil(width / 2f) * 2f, Mathf.Ceil(height / 2f) * 2f);
            _buttons.Add(_button);
            while (_buttons.Count < count) {
                _buttons.Add(Instantiate(_button, _button.transform.parent));
            }

            for (int i = 0; i < count; i++) {
                int answer = i;
                _buttons[i].onClick.AddListener(() => onAnswer(answer));
                _buttons[i].GetComponentInChildren<TextMeshProUGUI>().text = dialog.Answers[i].ToString();
                ((RectTransform)_buttons[i].transform).anchoredPosition = new Vector2(Mathf.Round((i - (count - 1) / 2f) * step), ButtonBottom - _window.sizeDelta.y / 2f);
            }
        }

        // Выбранный ответ нажать второй раз нельзя, а другой можно: пока не договорились, решение меняется
        public void ShowAnswers(int? mine, Phrase status) {
            for (int i = 0; i < _buttons.Count; i++) {
                _buttons[i].interactable = i != mine;
            }

            if (_status != null) {
                _status.text = status.ToString();
            }
        }

        private void CreateStatus() {
            _status = Instantiate(_text, _text.transform.parent);
            RectTransform place = _status.rectTransform;
            place.anchorMin = Vector2.zero;
            place.anchorMax = new Vector2(1f, 0f);
            place.sizeDelta = new Vector2(-SideMargin, StatusHeight);
            place.anchoredPosition = new Vector2(0f, StatusBottom);
        }
    }
}
