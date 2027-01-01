using TMPro;
using UnityEngine;

namespace Survival {
    public struct WarningLineData {
        public string Text, Hint;
        public Color Color;
    }

    public class WarningLineView : MonoBehaviour {
        [SerializeField]
        private TextMeshProUGUI _text;

        [SerializeField]
        private HintTarget _hint;

        public void SetData(WarningLineData data) {
            _text.SetText(data.Text, data.Color);
            _hint.Set(data.Hint);
        }
    }
}
