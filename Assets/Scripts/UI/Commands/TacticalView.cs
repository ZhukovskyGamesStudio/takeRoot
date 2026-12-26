using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Settlers.UI.Commands {
    public class TacticalView : MonoBehaviour {
        public GameObject TacticalContainer;

        public Toggle TacticalToggle;
        public TextMeshProUGUI TacticalDescription;

        public TextMeshProUGUI TacticalText;
        public Image TacticalIcon;
        public Image RegularIcon;

        [SerializeField]
        private OrderMarkerView _orderMarkerPrefab;

        private OrderMarkerView _orderMarker;
        private Action<bool> _onChange;

        public void Init(Action<bool> onChange) {
            _onChange = onChange;
        }

        public void ShowOrderMarker(Vector2 position, bool isAccepted) {
            if (_orderMarker == null) {
                _orderMarker = Instantiate(_orderMarkerPrefab);
            }

            _orderMarker.Play(position, isAccepted);
        }

        public void Change(bool isOn) {
            _onChange?.Invoke(isOn);
        }
    }
}