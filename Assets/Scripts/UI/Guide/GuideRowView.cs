using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Survival {
    // Строка оглавления: раздел со стрелкой или тема с отступом
    public class GuideRowView : MonoBehaviour {
        private const float SectionSize = 22f, TopicSize = 16f;

        [SerializeField]
        private Button _button;

        [SerializeField]
        private Image _arrow, _selection;

        [SerializeField]
        private GameObject _indent;

        [SerializeField]
        private Sprite _openIcon, _closedIcon;

        [SerializeField]
        private TextMeshProUGUI _text;

        private Action _onClick;

        private void Awake() {
            _button.onClick.AddListener(() => _onClick?.Invoke());
        }

        public void SetSection(string title, bool isOpen, Action onClick) {
            Set(title, true, false, onClick);
            _arrow.sprite = isOpen ? _openIcon : _closedIcon;
        }

        public void SetTopic(string title, bool isSelected, Action onClick) => Set(title, false, isSelected, onClick);

        private void Set(string title, bool isSection, bool isSelected, Action onClick) {
            _onClick = onClick;
            _text.text = title;
            _text.fontSize = isSection ? SectionSize : TopicSize;
            _arrow.gameObject.SetActive(isSection);
            _indent.SetActive(!isSection);
            _selection.enabled = isSelected;
        }
    }
}
