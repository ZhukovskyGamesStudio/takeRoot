using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Survival {
    // Погода и прогноз в правом верхнем углу
    public class WeatherView : MonoBehaviour {
        [SerializeField]
        private Image _weatherIcon, _seasonIcon;

        [SerializeField]
        private TextMeshProUGUI _temperature, _weather, _season;

        [SerializeField]
        private HintTarget _weatherHint;

        [SerializeField]
        private GameObject _forecast;

        [SerializeField]
        private List<ForecastView> _cells;

        [SerializeField]
        private WarningLineView _warningSample;

        [SerializeField]
        private Button _hideButton;

        [SerializeField]
        private TextMeshProUGUI _hideText;

        [SerializeField]
        private HintTarget _hideHint;

        private LineList<WarningLineView> _warnings;

        public void Init(UnityAction onHide) => _hideButton.onClick.AddListener(onHide);

        // Общий сигнал: все по домам
        public void SetHiding(string text, Color color, string hint) {
            _hideText.SetText(text, color);
            _hideHint.Set(hint);
        }

        public void SetWeather(Sprite icon, string temperature, Color temperatureColor, string weather, Color weatherColor, string hint) {
            _weatherIcon.SetIcon(icon);
            _temperature.SetText(temperature, temperatureColor);
            _weather.SetText(weather, weatherColor);
            _weatherHint.Set(hint);
        }

        public void SetSeason(Sprite icon, string season) {
            _seasonIcon.SetIcon(icon);
            _season.text = season;
        }

        public void SetForecast(IReadOnlyList<ForecastData> forecast) {
            _forecast.SetActive(forecast.Count > 0);
            for (int i = 0; i < _cells.Count; i++) {
                _cells[i].gameObject.SetActive(i < forecast.Count);
                if (i < forecast.Count) {
                    _cells[i].SetData(forecast[i]);
                }
            }
        }

        // Что случится скоро: отключения города, толпа
        public void SetWarnings(IReadOnlyList<WarningLineData> warnings) {
            _warnings ??= new LineList<WarningLineView>(_warningSample);
            _warnings.Show(warnings, (line, data) => line.SetData(data));
        }
    }
}
