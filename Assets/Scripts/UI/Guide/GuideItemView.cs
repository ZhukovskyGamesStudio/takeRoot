using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Survival {
    // Предмет со значком, ведёт на свою страницу
    public class GuideItemView : MonoBehaviour {
        private const float IconBox = 32f;

        [SerializeField]
        private Button _button;

        [SerializeField]
        private Image _icon;

        [SerializeField]
        private TextMeshProUGUI _text;

        private Action<string> _onClick;
        private string _pageId;

        private void Awake() {
            _button.onClick.AddListener(() => _onClick?.Invoke(_pageId));
        }

        public void SetData(GuideItem item, Action<string> onClick) {
            _pageId = item.PageId;
            _onClick = onClick;
            _text.text = item.Text;
            _icon.SetPixelIcon(item.Icon, IconBox);
        }
    }
}
