using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Survival {
    public class RoomFitView : MonoBehaviour {
        [SerializeField]
        private Image _icon;

        [SerializeField]
        private TextMeshProUGUI _text;

        public void SetData(RoomFitData data) {
            _icon.SetIcon(data.Icon);
            _text.SetText(data.Text, data.Color);
        }
    }
}
