using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // К каждой двери можно дойти от улицы. Где участок заперт со всех сторон, в ближайшем заборе открывается проход
    public class GatePlanner {
        private const int GateWidth = 4, WicketWidth = 2, ShortestPart = DistrictPlan.ShortestFence;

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
                    // Голый проём — последнее средство: только когда створке нигде нет места
                    if (FindGate(outside, inside, reached, true) is { } gate) {
                        OpenGate(gate);
                    } else if (FindFence(outside, inside, reached, true) is { } cell) {
                        OpenFence(cell);
                    } else if (FindGate(outside, inside, reached, false) is { } tight) {
                        OpenGate(tight);
                    } else if (FindFence(outside, inside, reached, false) is { } hole) {
                        OpenFence(hole);
                    }

                    Spread(reached, new[] { outside });
                }
            }
        }

        public void CutDetours() {
            Queue<FencePlan> left = new(_plan.Fences);
            while (left.Count > 0) {
                FencePlan fence = left.Dequeue();
                if (fence.Area.width < ShortestCut || FindCut(fence) is not { } cell) {
                    continue;
                }

                if (_plan.Gates.Find(g => !g.IsOpen && HasRoom(g) && g.Area.y == fence.Area.y && (g.Area.xMax == fence.Area.xMin || g.Area.xMin == fence.Area.xMax)) is { } gate) {
                    OpenGate(gate);
                    left.Enqueue(fence);
                    continue;
                }

                OpenFence(cell);
                foreach (FencePlan part in _plan.Fences.Where(f => f.Area.y == fence.Area.y && f.Area.xMin >= fence.Area.xMin && f.Area.xMax <= fence.Area.xMax)) {
                    left.Enqueue(part);
                }
            }
        }

        // Ближайшее к середине место, где свободно по обе стороны, а обойти далеко. Живые изгороди делят дворы, поэтому одной середины мало
        private Vector2Int? FindCut(FencePlan fence) {
            RectInt area = fence.Area;
            return area.GetCells().Where(c => new RectInt(c.x - WicketWidth, c.y - 2, 2 * WicketWidth, 5).GetCells().All(p => p.y == c.y || _plan.IsWalkable(p)) && CanCut(fence, c))
                .GroupBy(c => (c.x - area.xMin) / CutStep).Select(g => g.GroupBy(c => IsHidden(CreateGate(fence, c))).OrderBy(h => h.Key).First()).Select(g => (cell: g.ElementAt(g.Count() / 2), isHidden: g.Key))
                .OrderBy(p => p.isHidden).ThenBy(p => Mathf.Abs(p.cell.x - area.center.x))
                .Select(p => p.cell).Where(c => !IsNear(c + Vector2Int.up, c + Vector2Int.down)).Select(c => (Vector2Int?)c).FirstOrDefault();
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

        // Своей улицы нет: заходят со стороны соседнего квартала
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
        private GatePlan FindGate(Vector2Int door, HashSet<Vector2Int> inside, HashSet<Vector2Int> reached, bool isRoomy) {
            return _plan.Gates.Where(g => !g.IsOpen && (isRoomy ? HasRoom(g) : g.CanOpen || !g.IsCar))
                .Where(g => IsBeside(g, inside) && IsBeside(g, reached)).OrderBy(g => g.IsCar).ThenBy(IsHidden).ThenBy(g => (g.Area.min - door).sqrMagnitude).FirstOrDefault();

            // У открытой свободны все клетки, кроме первой
            bool IsBeside(GatePlan gate, HashSet<Vector2Int> cells) => Enumerable.Range(gate.Area.xMin + 1, gate.Area.width - 1).Any(x => cells.Contains(new Vector2Int(x, gate.Area.y - 1)) || cells.Contains(new Vector2Int(x, gate.Area.y + 1)));
        }

        // У открытой свободна вторая клетка, она и есть cell
        private GatePlan CreateGate(FencePlan fence, Vector2Int cell) {
            RectInt area = new(cell.x - 1, cell.y, WicketWidth, 1);
            return new GatePlan { Area = area, Owner = fence.Owner, Yard = GetYard(fence.Owner, area), IsOpen = true };
        }

        // Забор тянется до соседской изгороди, и его хвост стоит уже за участком владельца: там калитка принадлежит дому, чей двор рядом
        private PlacedHouse GetYard(PlacedHouse owner, RectInt opening) {
            return IsInside(owner) ? owner : _plan.Houses.Find(h => h.Plan.IsPrivate && IsInside(h) && opening.y >= h.Plot.yMin - 1 && opening.y <= h.Plot.yMax);

            bool IsInside(PlacedHouse house) => opening.xMin > house.Plot.xMin && opening.xMax < house.Plot.xMax;
        }

        // В заборе частного дома проход закрывает калитка между двумя столбами. В ограде школы это просто разрыв
        private bool CanCut(FencePlan fence, Vector2Int cell) {
            GatePlan gate = CreateGate(fence, cell);
            return !fence.Owner.Plan.IsPrivate || gate.Yard != null && gate.Area.xMin - fence.Area.xMin >= ShortestPart && fence.Area.xMax - gate.Area.xMax >= ShortestPart && HasRoom(gate);
        }

        // Створке есть куда открыться, и ни крыша, ни вещь ниже по экрану её не закрывают. Растения не в счёт: их уберут
        private bool HasRoom(GatePlan gate) {
            return gate.CanOpen && gate.Swing.GetCells().All(_plan.IsWalkable) && !_plan.Houses.Any(h => h.Position.y < gate.Area.y && h.Drawn.Overlaps(gate.View)) && !GetCovers(gate).Any(o => !IsPlant(o));
        }

        private bool IsHidden(GatePlan gate) => GetCovers(gate).Any();

        private IEnumerable<FurniturePlan> GetCovers(GatePlan gate) => _plan.Objects.Where(o => o.Position.y < gate.Area.y && GetView(o).Overlaps(gate.View));

        private static bool IsPlant(FurniturePlan item) => IsTree(item) || item.Type is FurnitureType.Bush;

        private static bool IsTree(FurniturePlan item) => item.Type is FurnitureType.RegularTree or FurnitureType.Birch or FurnitureType.YoungTree;

        private static RectInt GetView(FurniturePlan item) => IsTree(item) ? TreePlanner.GetCrown(item.Type, item.View, item.Position) : item.Drawn;

        private void OpenGate(GatePlan gate) {
            _plan.OpenGate(gate);
            Clear(gate);
        }

        private void OpenFence(Vector2Int cell) {
            FencePlan fence = _plan.Fences.Find(f => f.Area.Contains(cell));
            GatePlan gate = CreateGate(fence, cell);
            bool isGate = fence.Owner.Plan.IsPrivate && CanCut(fence, cell);
            RectInt opening = _plan.OpenFence(cell, fence.Owner.Plan.IsPrivate ? WicketWidth : GateWidth);
            if (isGate) {
                _plan.AddGate(gate);
                Clear(gate);
            } else {
                _plan.Gaps.Add(opening);
            }

            // Перед проходом ничего не поставят, и высокая трава в нём не растёт
            _plan.Passes.UnionWith(new RectInt(opening.xMin - 1, opening.y - 2, opening.width + 2, 5).GetCells());
        }

        private void Clear(GatePlan gate) {
            HashSet<FurniturePlan> covers = GetCovers(gate).Where(IsPlant).ToHashSet();
            _plan.RemoveObjects(covers.Contains);
        }

        // Клетка забора, сразу за которой уже можно дойти до улицы
        private Vector2Int? FindFence(Vector2Int door, HashSet<Vector2Int> inside, HashSet<Vector2Int> reached, bool isRoomy) {
            return _plan.Fences.SelectMany(f => f.Area.GetCells().Where(c => IsBetween(c + Vector2Int.up, c + Vector2Int.down) || IsBetween(c + Vector2Int.down, c + Vector2Int.up))
                    .Where(c => !isRoomy || CanCut(f, c)).Select(c => (cell: c, isHidden: isRoomy && IsHidden(CreateGate(f, c)))))
                .OrderBy(p => p.isHidden).ThenBy(p => (p.cell - door).sqrMagnitude).Select(p => (Vector2Int?)p.cell).FirstOrDefault();

            bool IsBetween(Vector2Int near, Vector2Int far) => inside.Contains(near) && reached.Contains(far);
        }
    }
}
