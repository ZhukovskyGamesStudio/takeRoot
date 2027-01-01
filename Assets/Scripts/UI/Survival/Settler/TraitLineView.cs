using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Survival {
    public struct TraitLineData {
        public Sprite Icon;
        public string Name, Description;
    }

    public class TraitLineView : MonoBehaviour {
        [SerializeField]
        private Image _icon;

        [SerializeField]
        private TextMeshProUGUI _name, _description;

        public void SetData(TraitLineData data) {
            _icon.SetIcon(data.Icon);
            _name.text = data.Name;
            _description.text = data.Description;
        }
    }
}
