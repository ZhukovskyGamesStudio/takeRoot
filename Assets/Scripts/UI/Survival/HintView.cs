using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Survival {
    // Подсказка у предмета интерфейса, одна на весь канвас
    public class HintView : MonoBehaviour {
        private const float Gap = 8f;

        [SerializeField]
        private RectTransform _panel;

        [SerializeField]
        private TextMeshProUGUI _text;

        private readonly Vector3[] _corners = new Vector3[4];
        private Object _owner;

        public void Show(Object owner, RectTransform target, string text) {
            _owner = owner;
            _text.text = text;
            _panel.gameObject.SetActive(true);
            // Поверх окон, которые открылись позже
            _panel.SetParent(GetComponentInParent<Canvas>().rootCanvas.transform, false);
            _panel.SetAsLastSibling();
            LayoutRebuilder.ForceRebuildLayoutImmediate(_panel);
            Place(target);
        }

        public void Hide(Object owner) {
            if (_owner == owner) {
                _owner = null;
                _panel.gameObject.SetActive(false);
            }
        }

        // Рядом с предметом с той стороны, где есть место: слева от правого края, справа от левого
        private void Place(RectTransform target) {
            RectTransform parent = (RectTransform)_panel.parent;
            target.GetWorldCorners(_corners);
            Vector2 min = parent.InverseTransformPoint(_corners[0]), max = parent.InverseTransformPoint(_corners[2]);
            Rect screen = parent.rect;
            Vector2 size = _panel.rect.size;
            float x = (min.x + max.x) / 2f > screen.center.x ? min.x - Gap - size.x : max.x + Gap;
            float y = Mathf.Min(max.y, screen.yMax - Gap);
            x = Mathf.Clamp(x, screen.xMin + Gap, screen.xMax - Gap - size.x);
            y = Mathf.Max(y, screen.yMin + Gap + size.y);
            _panel.localPosition = new Vector3(Mathf.Round(x), Mathf.Round(y));
        }
    }
}
