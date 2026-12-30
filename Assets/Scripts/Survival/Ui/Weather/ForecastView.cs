using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Survival {
    public struct ForecastData {
        public Sprite Icon;
        public string Temperature, Hours, Hint;
        public Color Color;
        public bool IsStrange;
    }

    public class ForecastView : MonoBehaviour {
        [SerializeField]
        private Image _icon;

        [SerializeField]
        private TextMeshProUGUI _temperature, _hours;

        [SerializeField]
        private GameObject _strangeMark;

        [SerializeField]
        private HintTarget _hint;

        public void SetData(ForecastData data) {
            _icon.SetIcon(data.Icon);
            _temperature.SetText(data.Temperature, data.Color);
            _hours.text = data.Hours;
            _strangeMark.SetActive(data.IsStrange);
            _hint.Set(data.Hint);
        }
    }
}
