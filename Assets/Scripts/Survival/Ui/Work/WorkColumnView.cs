using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Survival {
    public struct WorkColumnData {
        public Sprite Icon;
        public string Name, Hint;
    }

    // Клик по заголовку меняет приоритет сразу у всех
    public class WorkColumnView : MonoBehaviour, IPointerClickHandler {
        [SerializeField]
        private Image _icon;

        [SerializeField]
        private TextMeshProUGUI _name;

        [SerializeField]
        private HintTarget _hint;

        private Action<int, int> _onClick;
        private int _index;

        public void Init(WorkColumnData data, int index, Action<int, int> onClick) {
            _icon.SetIcon(data.Icon);
            _name.text = data.Name;
            _hint.Set(data.Hint);
            _index = index;
            _onClick = onClick;
        }

        public void OnPointerClick(PointerEventData eventData) => _onClick(_index, eventData.button == PointerEventData.InputButton.Right ? -1 : 1);
    }
}
