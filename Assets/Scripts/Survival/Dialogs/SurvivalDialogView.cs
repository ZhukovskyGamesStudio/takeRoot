using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Survival {
    public class SurvivalDialogView : MonoBehaviour {
        // Поля сверху и снизу текста и просвет между кнопками
        private const float Margins = 204f, ButtonGap = 20f, SideMargin = 60f, MinHeight = 320f, ButtonBottom = 66f;

        [SerializeField]
        private RectTransform _window;

        [SerializeField]
        private TextMeshProUGUI _title, _text;

        [SerializeField]
        private Button _button;

        public void Show(SurvivalDialog dialog, Action<int> onAnswer) {
            _title.text = dialog.Title;
            _text.text = dialog.Text;
            int count = dialog.Answers.Length;
            float step = ((RectTransform)_button.transform).sizeDelta.x + ButtonGap, width = Mathf.Max(_window.sizeDelta.x, step * count + SideMargin);
            _text.rectTransform.sizeDelta = new Vector2(-SideMargin, _text.rectTransform.sizeDelta.y);
            float height = Mathf.Max(MinHeight, _text.GetPreferredValues(dialog.Text, width - SideMargin, 0f).y + Margins);

            // Чётный размер: иначе рамка встаёт на полпикселя
            _window.sizeDelta = new Vector2(Mathf.Ceil(width / 2f) * 2f, Mathf.Ceil(height / 2f) * 2f);
            List<Button> buttons = new() { _button };
            while (buttons.Count < count) {
                buttons.Add(Instantiate(_button, _button.transform.parent));
            }

            for (int i = 0; i < count; i++) {
                int answer = i;
                buttons[i].onClick.AddListener(() => onAnswer(answer));
                buttons[i].GetComponentInChildren<TextMeshProUGUI>().text = dialog.Answers[i];
                ((RectTransform)buttons[i].transform).anchoredPosition = new Vector2(Mathf.Round((i - (count - 1) / 2f) * step), ButtonBottom - _window.sizeDelta.y / 2f);
            }
        }
    }
}
