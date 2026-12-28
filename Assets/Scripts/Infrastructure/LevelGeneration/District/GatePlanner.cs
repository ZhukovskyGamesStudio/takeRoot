using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // К каждой двери можно дойти от улицы. Где участок заперт со всех сторон, в ближайшем заборе открывается проход
    public class GatePlanner {
        private const int GateWidth = 4;
        private static readonly Vector2Int[] Steps = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };
        private readonly DistrictPlan _plan;

        public GatePlanner(DistrictPlan plan) => _plan = plan;

        public void OpenAll() {
            HashSet<Vector2Int> reached = new();
            List<Vector2Int> streets = GetStreets().Where(_plan.IsWalkable).ToList();
            Spread(reached, streets.Count > 0 ? streets : GetEdge());
            foreach (PlacedHouse house in _plan.Houses.Where(h => h.Plan.IsPrivate || h.Plan.IsSheds || h.Plan.IsPublic)) {
                foreach (PassagePlan door in house.Plan.Passages.Where(p => p.IsEntrance)) {
                    int y = house.Plan.IsPrivate && house.IsStreetOnNorth ? door.Area.yMax : door.Area.yMin - 1;
                    Vector2Int outside = house.Position + new Vector2Int(door.Area.xMin, y);
                    if (!reached.Contains(outside) && FindFence(outside, reached) is { } cell) {
                        _plan.OpenFence(cell, GateWidth);
                        Spread(reached, new[] { outside });
                    }
                }
            }
        }

        // Проезд сам бывает заперт, поэтому считаются только улицы
        private IEnumerable<Vector2Int> GetStreets() {
            return _plan.Roads.Where(r => r.IsStreet && !r.IsTrack).SelectMany(r => Enumerable.Range(0, Mathf.CeilToInt(CityCurve.GetLength(r.Points))).Select(i => Vector2Int.RoundToInt(CityCurve.GetPoint(r.Points, i).point)));
        }

        // Своей улицы нет: заходят из соседней клетки
        private IEnumerable<Vector2Int> GetEdge() {
            RectInt area = _plan.Area;
            return Enumerable.Range(area.xMin, area.width).SelectMany(x => new[] { new Vector2Int(x, area.yMin), new Vector2Int(x, area.yMax - 1) })
                .Concat(Enumerable.Range(area.yMin, area.height).SelectMany(y => new[] { new Vector2Int(area.xMin, y), new Vector2Int(area.xMax - 1, y) }));
        }

        private void Spread(HashSet<Vector2Int> reached, IEnumerable<Vector2Int> from) {
            Queue<Vector2Int> queue = new(from.Where(c => _plan.IsWalkable(c) && reached.Add(c)));
            while (queue.Count > 0) {
                Vector2Int cell = queue.Dequeue();
                foreach (Vector2Int next in Steps.Select(s => cell + s).Where(c => _plan.IsWalkable(c) && reached.Add(c))) {
                    queue.Enqueue(next);
                }
            }
        }

        // Клетка забора, сразу за которой уже можно дойти до улицы
        private Vector2Int? FindFence(Vector2Int door, HashSet<Vector2Int> reached) {
            HashSet<Vector2Int> inside = new();
            Spread(inside, new[] { door });
            return _plan.Fences.SelectMany(f => f.Area.GetCells())
                .Where(c => IsBetween(c + Vector2Int.up, c + Vector2Int.down) || IsBetween(c + Vector2Int.down, c + Vector2Int.up))
                .OrderBy(c => (c - door).sqrMagnitude).Select(c => (Vector2Int?)c).FirstOrDefault();

            bool IsBetween(Vector2Int near, Vector2Int far) => inside.Contains(near) && reached.Contains(far);
        }
    }
}
