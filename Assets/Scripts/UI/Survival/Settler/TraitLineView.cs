using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Survival {
    public struct TraitLineData {
        public Sprite Icon;
        public Phrase Name, Effect;
    }

    public class TraitLineView : MonoBehaviour {
        [SerializeField]
        private Image _icon;

        [SerializeField]
        private TextMeshProUGUI _name;

        // Числа характера
        [SerializeField]
        private HintTarget _hint;

        public void SetData(TraitLineData data) {
            _icon.SetIcon(data.Icon);
            _name.SetLocalized(data.Name);
            _hint.Set(data.Effect);
        }
    }
}
