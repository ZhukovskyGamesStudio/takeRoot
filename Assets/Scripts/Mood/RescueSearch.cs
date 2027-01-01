using System.Collections.Generic;
using UnityEngine;

namespace Survival {
    // Куда идти замерзающему. Считает вред, а не удобство: дорога по морозу вместе с тем, каково на месте.
    // Раньше из прохладной спальни уходили через метель в чужой подвал, где на три градуса теплее, и замерзали по дороге
    public class RescueSearch {
        // Столько часов отогреваются, а ослабевший проходит столько клеток за час
        private const float StayHours = 6f, CellsPerHour = 40f;
        // Любой вред хуже нескольких лишних градусов, а мокнуть под дождём вредно и без мороза
        private const float HarmBase = 5f, BadWeather = 10f;
        private const float WorthMoving = 10f, StepCost = 0.05f, ScoreWeight = 0.2f;

        private readonly ComfortService _comfort;
        private readonly SettlerComfort _limits;
        private readonly IRoomService _rooms;
        private readonly IClimateService _climate;
        private readonly IWeatherService _weather;
        private readonly IPathfindService _paths;
        private readonly List<(Vector2Int cell, float stay, float distance)> _places = new();

        public RescueSearch(ComfortService comfort, SettlerComfort limits, IRoomService rooms, IClimateService climate, IWeatherService weather, IPathfindService paths) {
            _comfort = comfort;
            _limits = limits;
            _rooms = rooms;
            _climate = climate;
            _weather = weather;
            _paths = paths;
        }

        // Ложь, если лучше остаться на месте
        public bool TryFind(AI.Settler settler, IEnumerable<(Vector2Int cell, float distance)> places, out Vector2Int best) {
            best = settler.PosOnGrid;
            float walk = StepCost + GetHarm(settler, _weather.OutdoorTemperature, true) / CellsPerHour;
            float bestHarm = GetStayHarm(settler, best) - WorthMoving;
            _places.Clear();
            foreach ((Vector2Int cell, float distance) in places) {
                _places.Add((cell, GetStayHarm(settler, cell) - _comfort.GetScore(settler, cell) * ScoreWeight, distance));
            }

            // По прямой не дальше, чем по дороге: места, которые уже не выиграют, дорогу не считают
            _places.Sort((a, b) => (a.stay + a.distance * walk).CompareTo(b.stay + b.distance * walk));
            bool isFound = false;
            foreach ((Vector2Int cell, float stay, float distance) in _places) {
                if (stay + distance * walk >= bestHarm) {
                    break;
                }

                List<Vector2> path = _paths.FindPath(settler.PosOnGrid, cell, settler.Mover as IPathfinderUser);
                if (path != null && stay + path.Count * walk < bestHarm) {
                    bestHarm = stay + path.Count * walk;
                    best = cell;
                    isFound = true;
                }
            }

            return isFound;
        }

        private float GetStayHarm(AI.Settler settler, Vector2Int cell) => GetHarm(settler, _climate.GetTemperature(cell), _rooms.Get(cell).IsOutdoors) * StayHours;

        private float GetHarm(AI.Settler settler, float temperature, bool isOutdoors) {
            (float min, float max) = _limits.GetDanger(settler);
            float excess = Mathf.Max(min - temperature, temperature - max);
            return (excess > 0f ? HarmBase + excess : 0f) + (isOutdoors && _comfort.IsBadWeather(settler) ? BadWeather : 0f);
        }
    }
}
