using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Survival {
    // Шкала под линзой: цвета, числа на границах и отрезки, где удобно каждой расе
    public class ClimateLegendView : MonoBehaviour {
        [SerializeField]
        private TextMeshProUGUI _title, _outdoors;

        [SerializeField]
        private LegendBandView _bandSample;

        private LineList<LegendBandView> _bands;

        public void SetScale(string title, IReadOnlyList<LegendBandData> bands) {
            _bands ??= new LineList<LegendBandView>(_bandSample);
            _title.text = title;
            _bands.Show(bands, (view, data) => view.SetData(data));
        }

        public void SetOutdoors(string text) => _outdoors.text = text;
    }
}
