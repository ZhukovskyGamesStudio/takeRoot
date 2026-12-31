using System.Collections.Generic;
using LevelGeneration;
using UnityEngine;

namespace Survival {
    // Куда медведь ходит за едой: вокруг берлоги, а голодный — по всей клетке и к грядкам
    public class BearRoute {
        private const int Tries = 40, NearRadius = 6;
        private const float FarmChance = 0.5f;

        private static readonly Vector2Int[] Sides = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };

        private readonly DenConfig _config;
        private readonly GiantMap _map;
        private readonly BearGround _ground;
        private readonly PlacedHouse _house;
        private readonly Vector2 _den, _start;

        public BearRoute(DenConfig config, GiantMap map, BearGround ground, DistrictPlan plan, PlacedHouse house) {
            _config = config;
            _map = map;
            _ground = ground;
            _house = house;
            _den = house.Area.center;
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
                if (!isShy && !_ground.Avoided.Contains(cell) && _map.IsOutdoors(cell) && !_map.IsTight(cell)) {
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
                    if (offset.sqrMagnitude < bestDistance && !_ground.Avoided.Contains(cell + offset) && _map.IsOutdoors(cell + offset)) {
                        best = cell + offset;
                        bestDistance = offset.sqrMagnitude;
                    }
                }
            }

            return best;
        }

        // Ближний край карты, до которого можно дойти по улице
        public Vector2Int PickExit(Vector2Int from) {
            Queue<Vector2Int> queue = new(new[] { from });
            HashSet<Vector2Int> seen = new() { from };
            while (queue.Count > 0) {
                Vector2Int cell = queue.Dequeue();
                if (IsEdge(cell)) {
                    return cell;
                }

                foreach (Vector2Int side in Sides) {
                    if (CanPass(cell + side) && seen.Add(cell + side)) {
                        queue.Enqueue(cell + side);
                    }
                }
            }

            return from;
        }

        private bool CanPass(Vector2Int cell) => !_ground.Avoided.Contains(cell) && (_map.IsOutdoors(cell) || _house.Area.Contains(cell) && _map.IsFree(cell));

        private bool IsEdge(Vector2Int cell) {
            RectInt area = _map.Area;
            return cell.x == area.xMin || cell.y == area.yMin || cell.x == area.xMax - 1 || cell.y == area.yMax - 1;
        }
    }
}
