using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Survival {
    // Название линзы, а у климата ещё и шкала: цвета, числа на границах и отрезки, где удобно каждой расе
    public class ClimateLegendView : MonoBehaviour {
        [SerializeField]
        private TextMeshProUGUI _title, _outdoors;

        [SerializeField]
        private LegendBandView _bandSample;

        // Всё, кроме названия
        [SerializeField]
        private List<GameObject> _scale;

        [SerializeField]
        private float _scaleWidth = 620f, _nameWidth = 220f;

        private LineList<LegendBandView> _bands;

        public void SetTitle(string key, bool hasScale) {
            _title.SetLocalized(key);
            _scale.ForEach(s => s.SetActive(hasScale));
            ((RectTransform)transform).SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, hasScale ? _scaleWidth : _nameWidth);
        }

        public void SetScale(IReadOnlyList<LegendBandData> bands) {
            _bands ??= new LineList<LegendBandView>(_bandSample);
            _bands.Show(bands, (view, data) => view.SetData(data));
        }

        public void SetOutdoors(string text) => _outdoors.text = text;
    }
}
