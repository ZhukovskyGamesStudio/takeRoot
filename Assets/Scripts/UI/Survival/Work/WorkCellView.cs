using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Survival {
    public class WorkCellView : MonoBehaviour, IPointerClickHandler {
        [SerializeField]
        private Image _back;

        [SerializeField]
        private TextMeshProUGUI _text;

        // По цвету на приоритет, с нуля
        [SerializeField]
        private Color[] _backs, _texts;

        private Action<int> _onClick;

        public void SetData(int priority, Action<int> onClick) {
            _onClick = onClick;
            _back.color = _backs[priority];
            _text.SetText(priority == 0 ? "-" : priority.ToString(), _texts[priority]);
        }

        public void OnPointerClick(PointerEventData eventData) => _onClick(eventData.button == PointerEventData.InputButton.Right ? -1 : 1);
    }
}
