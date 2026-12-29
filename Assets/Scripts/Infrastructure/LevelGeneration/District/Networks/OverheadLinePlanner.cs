using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Высокие линии: 10 кВ на бетонных столбах до железного киоска и 110 кВ на решётчатых опорах через всю клетку
    public class OverheadLinePlanner {
        private const float PoleStep = 104f, TowerStep = 240f, MidSag = 0.03f, HighSag = 0.035f;

        // Где на рисунках изоляторы, в клетках от левого нижнего угла места
        private static readonly Vector2[] PoleInsulators = { new(-0.13f, 16.5f), new(1f, 16.8f), new(2.12f, 16.5f) };
        private static readonly Vector2[] TowerInsulators = { new(-1.14f, 20.6f), new(7.14f, 20.6f), new(-3.69f, 25.2f), new(9.69f, 25.2f), new(-1.14f, 29.8f), new(7.14f, 29.8f) };

        // Ввод на крыше киоска, слева направо в том же порядке, что на столбе
        private static readonly Vector2[] KioskInsulators = { new(0.66f, 8.8f), new(1.19f, 8.8f), new(1.72f, 8.8f) };

        private readonly DistrictPlan _plan;

        // Кусты вплотную друг к другу — живая изгородь: дыр в ней не делают
        private readonly HashSet<FurniturePlan> _hedges;

        public OverheadLinePlanner(DistrictPlan plan) {
            _plan = plan;
            List<FurniturePlan> bushes = plan.Objects.Where(o => o.Type == FurnitureType.Bush).ToList();
            _hedges = bushes.Where(b => bushes.Any(o => o != b && o.Footprint.Overlaps(GetAround(b.Footprint)))).ToHashSet();
        }

        private static RectInt GetAround(RectInt area) => new(area.xMin - 1, area.yMin - 1, area.width + 2, area.height + 2);

        // Столбы вдоль каждого куска линии. На перекрёстках провода переходят с одной улицы на другую
        public NetworkTree AddMidVoltage(List<StreetMain> mains) {
            const float toEdge = 14f, junction = 44f;
            NetworkTree tree = new(NetworkKind.MidVoltage);
            List<(StreetMain main, List<NetworkNode> poles)> lines = new();
            foreach (StreetMain main in mains) {
                List<Vector2> way = main.Points;
                float length = CityCurve.GetLength(way), from = main.IsStartOutside ? toEdge : 2f, to = main.IsEndOutside ? length - toEdge : length - 2f;
                int spans = Mathf.Max(1, Mathf.RoundToInt((to - from) / PoleStep));
                List<NetworkNode> poles = new();
                foreach (float along in to > from ? Enumerable.Range(0, spans + 1).Select(i => Mathf.Lerp(from, to, i / (float)spans)) : new[] { length / 2f }) {
                    if (FindPlace(way, along, PoleStep / 3f, FurnitureType.MidVoltagePole) is not { } item) {
                        continue;
                    }

                    NetworkNode pole = CreatePole(tree, item);
                    if (poles.Count > 0) {
                        Hang(tree, poles[^1], pole, PoleInsulators, MidSag);
                    }

                    poles.Add(pole);
                }

                if (poles.Count == 0) {
                    continue;
                }

                if (main.IsStartOutside) {
                    AddEdge(tree, poles[0], way[0], main.IsFedAtStart, PoleInsulators, MidSag);
                }

                if (main.IsEndOutside) {
                    AddEdge(tree, poles[^1], way[^1], main.IsFedAtEnd, PoleInsulators, MidSag);
                }

                lines.Add((main, poles));
            }

            for (int i = 0; i < lines.Count; i++) {
                for (int j = i + 1; j < lines.Count; j++) {
                    if (!IsMeeting(lines[i].main, lines[j].main) && !IsMeeting(lines[j].main, lines[i].main) || tree.GetComponents().Any(c => c.Contains(lines[i].poles[0]) && c.Contains(lines[j].poles[0]))) {
                        continue;
                    }

                    (NetworkNode a, NetworkNode b) = lines[i].poles.SelectMany(a => lines[j].poles.Select(b => (a, b))).OrderBy(p => (p.a.Position - p.b.Position).sqrMagnitude).First();
                    Hang(tree, a, b, PoleInsulators, MidSag);
                }
            }

            return tree;

            static bool IsMeeting(StreetMain a, StreetMain b) => !a.IsStartOutside && CityCurve.GetNearest(b.Points, a.Points[0]).distance < junction || !a.IsEndOutside && CityCurve.GetNearest(b.Points, a.Points[^1]).distance < junction;
        }

        // Провода от ближайшего столба к вводу на крыше киоска. false — столбы далеко, нужен кабель
        public bool TryHangKiosk(NetworkTree tree, NetworkNode kiosk) {
            const float reach = 80f;
            NetworkNode pole = tree.Nodes.Where(n => n.Type == NetworkNodeType.Pole).OrderBy(n => (n.Position - kiosk.Position).sqrMagnitude).FirstOrDefault();
            if (pole == null || Vector2.Distance(pole.Position, kiosk.Position) > reach) {
                return false;
            }

            for (int i = 0; i < PoleInsulators.Length; i++) {
                Vector2 from = pole.Object.Position + PoleInsulators[i], to = kiosk.Object.Position + KioskInsulators[i];
                AddWire(from, to, Vector2.Distance(from, to) * MidSag, 1f);
            }

            tree.Add(pole, kiosk, new List<Vector2> { pole.Position, kiosk.Position }).IsOverhead = true;
            return true;
        }

        // Опоры стоят там, где нашлось место, провода прямые. Под ними остаются только кусты и молодые деревца
        public NetworkTree AddHighVoltage(List<Vector2> points) {
            const float corridor = 11f, firstTower = 60f;
            NetworkTree tree = new(NetworkKind.HighVoltage);
            foreach (StreetMain part in StreetMain.Cut(points, _plan.Area)) {
                float length = CityCurve.GetLength(part.Points);
                _plan.RemoveObjects(o => o.Type is FurnitureType.RegularTree or FurnitureType.Birch && CityCurve.IsNear(part.Points, o.Position, corridor));
                NetworkNode first = null, previous = null;
                for (float along = Mathf.Min(firstTower, length / 2f); along < length; along += TowerStep) {
                    if (FindPlace(part.Points, along, TowerStep / 4f, FurnitureType.HighVoltageTower) is not { } item) {
                        continue;
                    }

                    NetworkNode tower = CreatePole(tree, item);
                    if (previous != null) {
                        Hang(tree, previous, tower, TowerInsulators, HighSag);
                    }

                    first ??= tower;
                    previous = tower;
                }

                if (first != null) {
                    AddEdge(tree, first, part.Points[0], true, TowerInsulators, HighSag);
                    AddEdge(tree, previous, part.Points[^1], false, TowerInsulators, HighSag);
                }
            }

            return tree;
        }

        private static NetworkNode CreatePole(NetworkTree tree, FurniturePlan item) => new() { Type = NetworkNodeType.Pole, Kind = tree.Kind, Object = item, Position = item.Footprint.center - Vector2.one / 2f };

        private void Hang(NetworkTree tree, NetworkNode a, NetworkNode b, Vector2[] insulators, float sag) {
            tree.Add(a, b, new List<Vector2> { a.Position, b.Position }).IsOverhead = true;
            foreach (Vector2 insulator in insulators) {
                Vector2 from = a.Object.Position + insulator, to = b.Object.Position + insulator;
                AddWire(from, to, Vector2.Distance(from, to) * sag, 1f);
            }
        }

        private void AddEdge(NetworkTree tree, NetworkNode pole, Vector2 place, bool isSource, Vector2[] insulators, float sag) {
            NetworkNode edge = new() { Type = NetworkNodeType.Edge, Kind = tree.Kind, Position = place, IsSource = isSource };
            if (isSource) {
                tree.Roots.Add(edge);
            }

            tree.Add(edge, pole, new List<Vector2> { edge.Position, pole.Position }).IsOverhead = true;
            AddOutgoing(pole.Object, place, insulators, sag);
        }

        // Следующая опора уже за краем карты
        private void AddOutgoing(FurniturePlan item, Vector2 edge, Vector2[] insulators, float sag) {
            float step = insulators == TowerInsulators ? TowerStep : PoleStep;
            Vector2 way = edge - (Vector2)item.Position;
            foreach (Vector2 insulator in insulators) {
                AddWire(item.Position + insulator, item.Position + insulator + way.normalized * step, step * sag, Mathf.Clamp01(way.magnitude / step));
            }
        }

        // Рисунок сдвинут на полклетки от середины клетки
        private void AddWire(Vector2 from, Vector2 to, float sag, float part) {
            Vector2 half = Vector2.one / 2f;
            _plan.PowerLines.Add(new StreetLine { From = from - half, To = to - half, Sag = sag, Part = part });
        }

        // Ближайшее к нужному месту вдоль линии. Большие деревья линия уже убрала, молодое можно пересадить
        private FurniturePlan FindPlace(List<Vector2> way, float along, float reach, FurnitureType type) {
            // Мимо изгороди столб сдвигают и поперёк улицы
            float[] asides = type == FurnitureType.MidVoltagePole ? new[] { 0f, 1f, -1f, 2f, -2f, 3f, -3f } : new[] { 0f };
            FurnitureShape shape = FurnitureShapes.Get(type);
            float length = CityCurve.GetLength(way);
            foreach (bool canClear in new[] { false, true }) {
                for (float shift = 0f; shift < reach; shift += 2f) {
                    foreach (float place in new[] { along + shift, along - shift }.Where(p => p > 2f && p < length - 2f)) {
                        (Vector2 middle, Vector2 direction) = CityCurve.GetPoint(way, place);
                        foreach (Vector2 point in asides.Select(a => middle + Vector2.Perpendicular(direction) * a)) {
                            FurniturePlan item = new() { Type = type, Position = Vector2Int.RoundToInt(point - new Vector2(shape.Width - 1, shape.Depth - 1) / 2f) };
                            if (!item.Footprint.GetCells().All(c => IsFree(c, canClear)) || IsInTheWay(item, canClear)) {
                                continue;
                            }

                            _plan.RemoveObjects(o => IsPlant(o) && o.Footprint.Overlaps(item.Footprint));
                            _plan.AddObject(item);
                            return item;
                        }
                    }
                }
            }

            return null;
        }

        private bool IsPlant(FurniturePlan item) => item.Type is FurnitureType.RegularTree or FurnitureType.Birch or FurnitureType.YoungTree or FurnitureType.Bush && !_hedges.Contains(item);

        private bool IsFree(Vector2Int cell, bool canClear) => _plan.IsFree(cell) || canClear && _plan.Area.Contains(cell) && !_plan.IsBuilt(cell) && _plan.Objects.Any(o => IsPlant(o) && o.Footprint.Contains(cell));

        // За крышей от столба видна одна верхушка, перед дверью он мешает ходить, а вплотную к другому столбу сливается с ним
        private bool IsInTheWay(FurniturePlan item, bool canClear) {
            const int approach = 10, apart = 5, verge = 4;
            RectInt area = item.Footprint, around = GetAround(item.Footprint);
            return _plan.Houses.Any(h => h.Drawn.Overlaps(area) || h.Plan.IsPrivate && Shrink(h.Plot).Overlaps(area) || h.Plan.Passages.Any(p => p.IsEntrance && new RectInt(h.Position.x + p.Area.xMin - 1, h.Position.y + p.Area.yMin - approach, p.Area.width + 2, approach).Overlaps(area))) ||
                   _plan.Fences.Any(f => f.Area.Overlaps(around)) || _hedges.Any(h => h.Footprint.Overlaps(around)) || !canClear && _plan.Objects.Any(o => IsPlant(o) && o.Footprint.Overlaps(around)) || _plan.IsTouchingPavilion(area) || _plan.Playgrounds.Concat(_plan.Surfaces).Any(area.Overlaps) ||
                   _plan.Objects.Any(o => o.Type is FurnitureType.PowerPole or FurnitureType.Lamppost or FurnitureType.TallLamp or FurnitureType.MidVoltagePole && (o.Position - item.Position).sqrMagnitude < apart * apart);

            // У самого забора опора стоит, посреди огорода нет
            RectInt Shrink(RectInt plot) => new(plot.xMin + verge, plot.yMin + verge, Mathf.Max(0, plot.width - 2 * verge), Mathf.Max(0, plot.height - 2 * verge));
        }
    }
}
