using TMPro;
using UnityEngine;

namespace Survival {
    public struct ThoughtLineData {
        public string Value, Text, Hint;
        public Color Color;
    }

    public class ThoughtLineView : MonoBehaviour {
        [SerializeField]
        private TextMeshProUGUI _value, _text;

        [SerializeField]
        private HintTarget _hint;

        public void SetData(ThoughtLineData data) {
            _value.SetText(data.Value, data.Color);
            _text.text = data.Text;
            _hint.Set(data.Hint);
        }
    }
}
