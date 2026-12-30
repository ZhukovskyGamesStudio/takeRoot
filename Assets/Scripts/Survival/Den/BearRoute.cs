using System.Collections.Generic;
using System.Linq;
using LevelGeneration;
using UnityEngine;

namespace Survival {
    // Куда медведь ходит за едой: вокруг берлоги, а голодный — по всей клетке и к грядкам
    public class BearRoute {
        private const int Tries = 40, NearRadius = 6;
        private const float FarmChance = 0.5f;

        private readonly DenConfig _config;
        private readonly GiantMap _map;
        private readonly Vector2 _den, _start;

        public BearRoute(DenConfig config, GiantMap map, DistrictPlan plan, Vector2 den) {
            _config = config;
            _map = map;
            _den = den;
            _start = plan.StartHouse?.Area.center ?? plan.Area.center;
        }

        public Vector2Int? Pick(bool isHungry, int day) {
            if (isHungry && Random.value < FarmChance && ActiveObjects<FarmingPlot>.All is { Count: > 0 } plots) {
                Vector2Int plot = FindNear(Vector2Int.RoundToInt(plots[Random.Range(0, plots.Count)].transform.position));
                if (_map.IsOutdoors(plot)) {
                    return plot;
                }
            }

            float radius = isHungry ? _config.HungryRoamRadius : _config.RoamRadius;
            for (int i = 0; i < Tries; i++) {
                Vector2Int cell = Vector2Int.RoundToInt(_den + Random.insideUnitCircle * radius);
                bool isShy = day <= _config.ShyDays && Vector2.Distance(cell, _start) < _config.ShyDistance;
                if (!isShy && _map.IsOutdoors(cell) && !_map.IsTight(cell)) {
                    return cell;
                }
            }

            return null;
        }

        // Шум был в доме — медведь подойдёт к стене снаружи
        public Vector2Int FindNear(Vector2Int cell) {
            Vector2Int best = cell;
            int bestDistance = int.MaxValue;
            for (int x = -NearRadius; x <= NearRadius; x++) {
                for (int y = -NearRadius; y <= NearRadius; y++) {
                    Vector2Int offset = new(x, y);
                    if (offset.sqrMagnitude < bestDistance && _map.IsOutdoors(cell + offset)) {
                        best = cell + offset;
                        bestDistance = offset.sqrMagnitude;
                    }
                }
            }

            return best;
        }

        // Ближний край карты
        public Vector2Int PickExit(Vector2Int from) {
            RectInt area = _map.Area;
            IEnumerable<Vector2Int> edge = Enumerable.Range(area.xMin, area.width).SelectMany(x => new[] { new Vector2Int(x, area.yMin), new Vector2Int(x, area.yMax - 1) })
                .Concat(Enumerable.Range(area.yMin, area.height).SelectMany(y => new[] { new Vector2Int(area.xMin, y), new Vector2Int(area.xMax - 1, y) }));
            return edge.Where(_map.IsOutdoors).OrderBy(c => (c - from).sqrMagnitude).DefaultIfEmpty(from).First();
        }
    }
}
