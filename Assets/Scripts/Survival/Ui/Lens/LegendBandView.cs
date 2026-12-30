using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Survival {
    public struct LegendBandData {
        public Color Color;

        // Число на правой границе, у последней ступени пусто
        public string Border;
        public bool IsGoodForPlants, IsGoodForRobots;
    }

    public class LegendBandView : MonoBehaviour {
        [SerializeField]
        private Image _color, _plants, _robots;

        [SerializeField]
        private TextMeshProUGUI _border;

        public void SetData(LegendBandData data) {
            _color.color = data.Color;
            _border.text = data.Border;
            _plants.enabled = data.IsGoodForPlants;
            _robots.enabled = data.IsGoodForRobots;
        }
    }
}
