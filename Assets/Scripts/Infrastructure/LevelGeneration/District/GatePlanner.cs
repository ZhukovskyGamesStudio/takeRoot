using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // К каждой двери можно дойти от улицы. Где участок заперт со всех сторон, в ближайшем заборе открывается проход
    public class GatePlanner {
        private const int GateWidth = 4, WicketWidth = 2;

        // Обойти забор дольше этого — открывается проход. Однажды сплошной ряд участков в полтораста клеток
        // заставлял поселенцев зимой идти домой семнадцать часов, и они замерзали и разряжались в виду своего дома
        private const int MaxDetour = 60, ShortestCut = 12, CutStep = 12;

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
                    if (reached.Contains(outside)) {
                        continue;
                    }

                    HashSet<Vector2Int> inside = new();
                    Spread(inside, new[] { outside });
                    if (FindGate(outside, inside, reached) is { } gate) {
                        _plan.OpenGate(gate);
                    } else if (FindFence(outside, inside, reached) is { } cell) {
                        OpenFence(cell, inside);
                    }

                    Spread(reached, new[] { outside });
                }
            }
        }

        public void CutDetours() {
            Queue<FencePlan> left = new(_plan.Fences);
            while (left.Count > 0) {
                FencePlan fence = left.Dequeue();
                if (fence.Area.width < ShortestCut || FindCut(fence.Area) is not { } cell) {
                    continue;
                }

                if (_plan.Gates.Find(g => !g.IsOpen && g.CanOpen && g.Area.y == fence.Area.y && (g.Area.xMax == fence.Area.xMin || g.Area.xMin == fence.Area.xMax)) is { } gate) {
                    _plan.OpenGate(gate);
                    left.Enqueue(fence);
                    continue;
                }

                OpenFence(cell, new HashSet<Vector2Int>(new RectInt(cell.x - WicketWidth, cell.y + 1, 2 * WicketWidth, 1).GetCells().Where(_plan.IsWalkable)));
                foreach (FencePlan part in _plan.Fences.Where(f => f.Area.y == fence.Area.y && f.Area.xMin >= fence.Area.xMin && f.Area.xMax <= fence.Area.xMax)) {
                    left.Enqueue(part);
                }
            }
        }

        // Ближайшее к середине место, где свободно по обе стороны, а обойти далеко. Живые изгороди делят дворы, поэтому одной середины мало
        private Vector2Int? FindCut(RectInt fence) {
            return fence.GetCells().Where(c => new RectInt(c.x - WicketWidth, c.y - 2, 2 * WicketWidth, 5).GetCells().All(p => p.y == c.y || _plan.IsWalkable(p)))
                .GroupBy(c => (c.x - fence.xMin) / CutStep).Select(g => g.ElementAt(g.Count() / 2)).OrderBy(c => Mathf.Abs(c.x - fence.center.x))
                .Where(c => !IsNear(c + Vector2Int.up, c + Vector2Int.down)).Select(c => (Vector2Int?)c).FirstOrDefault();
        }

        private bool IsNear(Vector2Int from, Vector2Int to) {
            HashSet<Vector2Int> seen = new() { from };
            List<Vector2Int> edge = new() { from };
            for (int step = 0; step < MaxDetour && edge.Count > 0; step++) {
                edge = edge.SelectMany(c => Steps.Select(s => c + s)).Where(c => _plan.IsWalkable(c) && seen.Add(c)).ToList();
                if (seen.Contains(to)) {
                    return true;
                }
            }

            return false;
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

        // Запертая калитка, а если её нет, ворота: за ними уже улица
        private GatePlan FindGate(Vector2Int door, HashSet<Vector2Int> inside, HashSet<Vector2Int> reached) {
            return _plan.Gates.Where(g => !g.IsOpen && (g.CanOpen || !g.IsCar))
                .Where(g => IsBeside(g, inside) && IsBeside(g, reached)).OrderBy(g => g.IsCar).ThenBy(g => (g.Area.min - door).sqrMagnitude).FirstOrDefault();

            // У открытой свободны все клетки, кроме первой
            bool IsBeside(GatePlan gate, HashSet<Vector2Int> cells) => Enumerable.Range(gate.Area.xMin + 1, gate.Area.width - 1).Any(x => cells.Contains(new Vector2Int(x, gate.Area.y - 1)) || cells.Contains(new Vector2Int(x, gate.Area.y + 1)));
        }

        // В заборе частного дома проход закрывает калитка, если створке есть куда открыться
        private void OpenFence(Vector2Int cell, HashSet<Vector2Int> inside) {
            FencePlan fence = _plan.Fences.Find(f => f.Area.Contains(cell));
            if (!fence.Owner.Plan.IsPrivate) {
                _plan.OpenFence(cell, GateWidth);
                return;
            }

            RectInt opening = _plan.OpenFence(cell, WicketWidth);
            GatePlan gate = new() { Area = opening, Owner = fence.Owner, IsOpen = true };
            bool isFenced = new[] { opening.xMin - 1, opening.xMax }.All(x => _plan.Fences.Any(f => f.Area.Contains(new Vector2Int(x, opening.y))));
            if (gate.CanOpen && isFenced && opening.width == WicketWidth && inside.Contains(new Vector2Int(opening.xMin + 1, opening.y + 1))) {
                _plan.AddGate(gate);
            }
        }

        // Клетка забора, сразу за которой уже можно дойти до улицы
        private Vector2Int? FindFence(Vector2Int door, HashSet<Vector2Int> inside, HashSet<Vector2Int> reached) {
            return _plan.Fences.SelectMany(f => f.Area.GetCells())
                .Where(c => IsBetween(c + Vector2Int.up, c + Vector2Int.down) || IsBetween(c + Vector2Int.down, c + Vector2Int.up))
                .OrderBy(c => (c - door).sqrMagnitude).Select(c => (Vector2Int?)c).FirstOrDefault();

            bool IsBetween(Vector2Int near, Vector2Int far) => inside.Contains(near) && reached.Contains(far);
        }
    }
}
