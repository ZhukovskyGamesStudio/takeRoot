using System;
using System.Collections.Generic;
using UnityEngine;

namespace Survival {
    // Каркас: пока везде как на улице
    public class ClimateService : IClimateService {
        private readonly IWeatherService _weather;

        public event Action Updated;

        public ClimateService(IWeatherService weather) {
            _weather = weather;
        }

        public float GetTemperature(Vector2Int cell) => _weather.OutdoorTemperature;
        public float GetHumidity(Vector2Int cell) => _weather.OutdoorHumidity;
        public float GetLight(Vector2Int cell) => _weather.Sunlight;
        public float GetTemperature(Room room) => _weather.OutdoorTemperature;
        public float GetHumidity(Room room) => _weather.OutdoorHumidity;

        public float GetLight(Room room) => _weather.Sunlight;

        public void GetReasons(Room room, List<ClimateReason> reasons) {
            reasons.Clear();
        }

        public void GetHumidityReasons(Room room, List<ClimateReason> reasons) {
            reasons.Clear();
        }

        public void Invalidate(Vector2Int cell) {
            Updated?.Invoke();
        }

        public void SetInsulation(Vector2Int cell, float insulation) {
            Updated?.Invoke();
        }
    }
}
