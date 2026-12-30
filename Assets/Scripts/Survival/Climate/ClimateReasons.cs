using System.Collections.Generic;
using UnityEngine;

namespace Survival {
    // Раскладывает воздух комнаты на причины: «печка +6», «сквозняк −4»
    public class ClimateReasons {
        // По этим причинам ещё и советуют, что сделать
        public const string Radiator = "батарея", Windows = "окна", Draught = "сквозняк через проём", StreetDraught = "сквозняк с улицы";

        // Слабее — шум, игроку он не поможет
        private const float LeastDegrees = 0.3f, LeastPercents = 1f;

        private readonly ClimateService _climate;
        private readonly ClimateConfig _config;
        private readonly IWeatherService _weather;
        private readonly Dictionary<string, ClimateReason> _found = new();

        public ClimateReasons(ClimateService climate, ClimateConfig config, IWeatherService weather) {
            _climate = climate;
            _config = config;
            _weather = weather;
        }

        public void GetHeat(RoomClimate climate, List<ClimateReason> reasons) {
            reasons.Clear();
            if (climate == null) {
                return;
            }

            _found.Clear();
            float conductance = _climate.GetHeatBalance(climate).speed * climate.Size;
            foreach (ClimateLink link in climate.Links) {
                Add(GetKey(link), link.CurrentHeat * (_climate.GetTemperatureBeyond(link, climate.Room) - climate.Temperature) / conductance, link.Place);
            }

            foreach (Radiator radiator in climate.Radiators) {
                if (_climate.IsWorking(radiator)) {
                    Add(Radiator, _config.RadiatorPower * (_climate.GetRadiatorTemperature() - climate.Temperature) / conductance, radiator.Cell);
                }
            }

            const float cellsPerHeat = 100f;
            foreach (IClimateSource source in climate.Sources) {
                Add(GetKey(source), source.Heat * cellsPerHeat / conductance, source.Cell);
            }

            Add("свои роботы", climate.Robots * _config.RobotHeat * cellsPerHeat / conductance, null);
            Add("солнце в окнах", _climate.GetSunHeat(climate) / conductance, null);
            Add("обратный снег", _weather.Weather.Value == WeatherType.ReversedSnow ? _config.ReversedSnowHeat : 0f, null);
            Collect(reasons, LeastDegrees);
        }

        public void GetMoisture(RoomClimate climate, List<ClimateReason> reasons) {
            reasons.Clear();
            if (climate == null) {
                return;
            }

            _found.Clear();
            float conductance = _climate.GetVaporBalance(climate).speed * climate.Size, full = AirVapor.GetFull(climate.Temperature);
            foreach (ClimateLink link in climate.Links) {
                if (link.CurrentMoisture > 0f) {
                    Add(GetKey(link), link.CurrentMoisture * (_climate.GetVaporBeyond(link, climate.Room) - climate.Vapor) / full * 100f / conductance, link.Place);
                }
            }

            foreach (Radiator radiator in climate.Radiators) {
                Add(Radiator, _climate.IsWorking(radiator) ? -_config.RadiatorDrying * 100f / conductance : 0f, radiator.Cell);
            }

            foreach (IClimateSource source in climate.Sources) {
                Add(GetKey(source), source.Moisture * 100f / conductance, source.Cell);
            }

            Add("свои растения", climate.Plants * _config.PlantMoisture * 100f / conductance, null);
            Add("стены и вещи", _config.MoistureInWalls * climate.Size * (climate.OwnHumidity - climate.Humidity) / conductance, null);
            Collect(reasons, LeastPercents);
        }

        private void Add(string key, float degrees, Vector2Int? cell) {
            bool isKnown = _found.TryGetValue(key, out ClimateReason reason);
            _found[key] = new ClimateReason { Key = key, Degrees = reason.Degrees + degrees, Cell = isKnown ? reason.Cell : cell };
        }

        private void Collect(List<ClimateReason> reasons, float least) {
            foreach (ClimateReason reason in _found.Values) {
                if (Mathf.Abs(reason.Degrees) >= least) {
                    reasons.Add(reason);
                }
            }

            reasons.Sort((a, b) => Mathf.Abs(b.Degrees).CompareTo(Mathf.Abs(a.Degrees)));
        }

        private static string GetKey(IClimateSource source) => source is INamedClimateSource named ? named.NameKey : "приборы";

        private static string GetKey(ClimateLink link) {
            bool isOutside = link.Other is { IsOutdoors: true };
            return link.Kind switch {
                ClimateLinkKind.Window => link.Insulation > 0f ? "утеплённые окна" : Windows,
                ClimateLinkKind.Passage when link.IsClosed => isOutside ? "входная дверь" : "соседние комнаты",
                ClimateLinkKind.Passage when link.Insulation > 0f => "занавешенный проём",
                ClimateLinkKind.Passage => isOutside ? StreetDraught : Draught,
                ClimateLinkKind.Stairs => "лестница",
                ClimateLinkKind.Ground => "земля",
                ClimateLinkKind.Roof => "крыша",
                _ => isOutside ? "наружные стены" : "соседние комнаты"
            };
        }
    }
}
