using TMPro;
using UnityEngine;

namespace Survival {
    public class TextLineView : MonoBehaviour {
        [SerializeField]
        private TextMeshProUGUI _text;

        public void SetText(string text) => _text.text = text;
    }
}
