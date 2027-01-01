using System;
using System.Collections.Generic;
using UnityEngine;

namespace Survival {
    public class ClimateLegendPresenter : TimedPresenter {
        private const float Interval = 0.2f;

        private readonly ClimateLegendView _view;
        private readonly SurvivalUiConfig _config;
        private readonly IOverlayService _overlays;
        private readonly IWeatherService _weather;
        private OverlayType _shown = OverlayType.None;

        public ClimateLegendPresenter(ClimateLegendView view, SurvivalUiConfig config, IOverlayService overlays, IWeatherService weather, IUpdateService updateService) : base(updateService, Interval) {
            _view = view;
            _config = config;
            _overlays = overlays;
            _weather = weather;
            _view.gameObject.SetActive(false);
        }

        protected override void Refresh() {
            OverlayType current = _overlays.Current;
            bool isTemperature = current == OverlayType.Temperature, isLens = isTemperature || current == OverlayType.Humidity;
            if (current != _shown) {
                _shown = current;
                _view.gameObject.SetActive(current != OverlayType.None);
                _view.SetTitle(LensName.GetKey(current), isLens);
                if (isLens) {
                    ShowScale(isTemperature);
                }
            }

            if (isLens) {
                _view.SetOutdoors(Localization.Get("на улице {0}", isTemperature ? _weather.OutdoorTemperature.ToDegrees() : Mathf.RoundToInt(_weather.OutdoorHumidity) + " %"));
            }
        }

        private void ShowScale(bool isTemperature) {
            ClimateScale scale = isTemperature ? _config.Temperature : _config.Humidity;
            Func<Comfort, float, ComfortLevel> getLevel = isTemperature ? (c, v) => c.GetTemperature(v) : (c, v) => c.GetHumidity(v);
            List<LegendBandData> bands = new();
            float from = scale.Min;
            for (int i = 0; i < scale.Bands.Count; i++) {
                ClimateScale.Band band = scale.Bands[i];
                float middle = (from + band.Max) / 2f;
                bands.Add(new LegendBandData {
                    Color = band.Color,
                    Border = i == scale.Bands.Count - 1 ? string.Empty : Mathf.RoundToInt(band.Max) + (isTemperature ? string.Empty : "%"),
                    IsGoodForPlants = getLevel(Comfort.Get(Race.Plants), middle) == ComfortLevel.Good,
                    IsGoodForRobots = getLevel(Comfort.Get(Race.Robots), middle) == ComfortLevel.Good
                });
                from = band.Max;
            }

            _view.SetScale(bands);
        }
    }
}
