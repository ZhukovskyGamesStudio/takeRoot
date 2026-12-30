using UnityEngine;
using UnityEngine.EventSystems;

namespace Survival {
    // Над чем появляется подсказка
    public class HintTarget : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler {
        private HintView _view;
        private bool _isShown;

        // Уже переведённый текст. Пусто — подсказки нет
        public string Text { get; private set; }

        public void Set(string text) {
            if (Text == text) {
                return;
            }

            Text = text;
            if (_isShown) {
                Show();
            }
        }

        public void OnPointerEnter(PointerEventData eventData) => Show();
        public void OnPointerExit(PointerEventData eventData) => Hide();
        private void OnDisable() => Hide();

        public void Show() {
            if (string.IsNullOrEmpty(Text)) {
                Hide();
                return;
            }

            if (_view == null) {
                _view = GetComponentInParent<Canvas>().rootCanvas.GetComponentInChildren<HintView>(true);
            }

            if (_view != null) {
                _isShown = true;
                _view.Show(this, (RectTransform)transform, Text);
            }
        }

        private void Hide() {
            if (_isShown) {
                _isShown = false;
                _view.Hide(this);
            }
        }
    }
}
