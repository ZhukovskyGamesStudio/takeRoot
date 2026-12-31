using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Высокие линии: 10 кВ на бетонных столбах до железного киоска и 110 кВ на решётчатых опорах через всю клетку
    public class OverheadLinePlanner {
        private const float PoleStep = 104f, TowerStep = 240f, MidSag = 0.03f, HighSag = 0.035f;

        // Траверса столба стоит поперёк линии: у улицы вверх по экрану её видно спереди, у улицы вбок с торца, а на углу их две, одна под другой
        private const int FrontView = 0, SideView = 1, CornerView = 2;

        // Где на рисунках изоляторы, в клетках от левого нижнего угла места
        private static readonly Insulator[] FrontInsulators = { new(-0.13f, 16.5f), new(1f, 16.8f), new(2.12f, 16.5f) };
        private static readonly Insulator[] LowInsulators = { new(-0.13f, 14.63f), new(1f, 16.8f), new(2.12f, 14.63f) };
        private static readonly Insulator[] SideInsulators = { new(0.66f, 17.47f, 16.5f), new(1f, 16.8f), new(0.66f, 15.53f, 16.5f) };
        private static readonly Insulator[] TowerInsulators = { new(-1.14f, 20.6f), new(7.14f, 20.6f), new(-3.69f, 25.2f), new(9.69f, 25.2f), new(-1.14f, 29.8f), new(7.14f, 29.8f) };

        // Ввод на крыше киоска, слева направо
        private static readonly Insulator[] KioskInsulators = { new(0.66f, 8.8f), new(1.19f, 8.8f), new(1.72f, 8.8f) };

        // Провода столбов вешают, когда уже известно, в какие стороны от каждого идут линии
        private readonly List<Span> _spans = new();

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
                        HangLater(tree, poles[^1], pole);
                    }

                    poles.Add(pole);
                }

                if (poles.Count == 0) {
                    continue;
                }

                if (main.IsStartOutside) {
                    AddEdgeLater(tree, poles[0], way[0], main.IsFedAtStart);
                }

                if (main.IsEndOutside) {
                    AddEdgeLater(tree, poles[^1], way[^1], main.IsFedAtEnd);
                }

                lines.Add((main, poles));
            }

            for (int i = 0; i < lines.Count; i++) {
                for (int j = i + 1; j < lines.Count; j++) {
                    if (!IsMeeting(lines[i].main, lines[j].main) && !IsMeeting(lines[j].main, lines[i].main) || tree.GetComponents().Any(c => c.Contains(lines[i].poles[0]) && c.Contains(lines[j].poles[0]))) {
                        continue;
                    }

                    (NetworkNode a, NetworkNode b) = lines[i].poles.SelectMany(a => lines[j].poles.Select(b => (a, b))).OrderBy(p => (p.a.Position - p.b.Position).sqrMagnitude).First();
                    HangLater(tree, a, b);
                }
            }

            return tree;

            static bool IsMeeting(StreetMain a, StreetMain b) => !a.IsStartOutside && CityCurve.GetNearest(b.Points, a.Points[0]).distance < junction || !a.IsEndOutside && CityCurve.GetNearest(b.Points, a.Points[^1]).distance < junction;
        }

        // Провода от ближайшего столба к вводу на крыше киоска. false — столбы далеко, нужен кабель
        public bool TryHangKiosk(NetworkTree tree, NetworkNode kiosk) {
            const float reach = 80f, corridor = 5f;
            NetworkNode pole = tree.Nodes.Where(n => n.Type == NetworkNodeType.Pole).OrderBy(n => (n.Position - kiosk.Position).sqrMagnitude).FirstOrDefault();
            if (pole == null || Vector2.Distance(pole.Position, kiosk.Position) > reach) {
                return false;
            }

            // Провода не лежат на кронах
            List<Vector2> way = new() { pole.Position, kiosk.Position };
            _plan.RemoveObjects(o => o.Type is FurnitureType.RegularTree or FurnitureType.Birch && CityCurve.IsNear(way, o.Position, corridor));
            _spans.Add(new Span { From = pole.Object, Kiosk = kiosk.Object, Way = kiosk.Position - pole.Position });
            tree.Add(pole, kiosk, new List<Vector2> { pole.Position, kiosk.Position }).IsOverhead = true;
            return true;
        }

        // Когда все линии 10 кВ проведены
        public void HangMidVoltage() {
            foreach (IGrouping<FurniturePlan, bool> pole in _spans.SelectMany(s => new[] { (pole: s.From, isSide: IsSide(s.Way)), (pole: s.To, isSide: IsSide(s.Way)) }).Where(p => p.pole != null).GroupBy(p => p.pole, p => p.isSide)) {
                pole.Key.View = pole.Distinct().Count() > 1 ? CornerView : pole.First() ? SideView : FrontView;
            }

            foreach (Span span in _spans) {
                Insulator[] from = GetInsulators(span.From, span.Way);
                if (span.Kiosk != null) {
                    HangKiosk(span, from);
                } else if (span.To != null) {
                    Hang(span.From, span.To, from, GetInsulators(span.To, span.Way), MidSag);
                } else {
                    AddOutgoing(span.From, span.Way, from, PoleStep, MidSag);
                }
            }
        }

        private static bool IsSide(Vector2 way) => Mathf.Abs(way.x) > Mathf.Abs(way.y);

        private static Insulator[] GetInsulators(FurniturePlan pole, Vector2 way) => IsSide(way) ? SideInsulators : pole.View == CornerView ? LowInsulators : FrontInsulators;

        // Крайние провода не должны пересечься по дороге
        private void HangKiosk(Span span, Insulator[] from) {
            Vector2 first = span.From.Position + from[0].Place, last = span.From.Position + from[^1].Place;
            Vector2 left = span.Kiosk.Position + KioskInsulators[0].Place, right = span.Kiosk.Position + KioskInsulators[^1].Place;
            Insulator[] to = IsCrossing(first, left, last, right) ? KioskInsulators.Reverse().ToArray() : KioskInsulators;
            Hang(span.From, span.Kiosk, from, to, MidSag);

            static bool IsCrossing(Vector2 a, Vector2 b, Vector2 c, Vector2 d) => GetSide(a, b, c) != GetSide(a, b, d) && GetSide(c, d, a) != GetSide(c, d, b);
            static bool GetSide(Vector2 a, Vector2 b, Vector2 p) => (b.x - a.x) * (p.y - a.y) > (b.y - a.y) * (p.x - a.x);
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
                        Connect(tree, previous, tower);
                        Hang(previous.Object, tower.Object, TowerInsulators, TowerInsulators, HighSag);
                    }

                    first ??= tower;
                    previous = tower;
                }

                if (first != null) {
                    AddTowerEdge(first, part.Points[0], true);
                    AddTowerEdge(previous, part.Points[^1], false);
                }
            }

            return tree;

            void AddTowerEdge(NetworkNode tower, Vector2 place, bool isSource) {
                AddEdge(tree, tower, place, isSource);
                AddOutgoing(tower.Object, place - tower.Object.Position, TowerInsulators, TowerStep, HighSag);
            }
        }

        private static NetworkNode CreatePole(NetworkTree tree, FurniturePlan item) => new() { Type = NetworkNodeType.Pole, Kind = tree.Kind, Object = item, Position = item.Footprint.center - Vector2.one / 2f };

        private static void Connect(NetworkTree tree, NetworkNode a, NetworkNode b) => tree.Add(a, b, new List<Vector2> { a.Position, b.Position }).IsOverhead = true;

        private void HangLater(NetworkTree tree, NetworkNode a, NetworkNode b) {
            Connect(tree, a, b);
            _spans.Add(new Span { From = a.Object, To = b.Object, Way = b.Position - a.Position });
        }

        private void AddEdgeLater(NetworkTree tree, NetworkNode pole, Vector2 place, bool isSource) {
            AddEdge(tree, pole, place, isSource);
            _spans.Add(new Span { From = pole.Object, Way = place - pole.Object.Position });
        }

        private static void AddEdge(NetworkTree tree, NetworkNode pole, Vector2 place, bool isSource) {
            NetworkNode edge = new() { Type = NetworkNodeType.Edge, Kind = tree.Kind, Position = place, IsSource = isSource };
            if (isSource) {
                tree.Roots.Add(edge);
            }

            Connect(tree, edge, pole);
        }

        // Рисунок сдвинут на полклетки от середины клетки
        private void Hang(FurniturePlan a, FurniturePlan b, Insulator[] fromInsulators, Insulator[] toInsulators, float sag) {
            Vector2 half = Vector2.one / 2f;
            for (int i = 0; i < fromInsulators.Length; i++) {
                Vector2 from = a.Position + fromInsulators[i].Place - half, to = b.Position + toInsulators[i].Place - half;
                _plan.PowerLines.Add(new StreetLine { From = from, To = to, Sag = Vector2.Distance(from, to) * sag, Part = 1f, FromHeight = fromInsulators[i].Height, ToHeight = toInsulators[i].Height, FromPole = a, ToPole = b });
            }
        }

        // Следующая опора уже за краем карты
        private void AddOutgoing(FurniturePlan item, Vector2 way, Insulator[] insulators, float step, float sag) {
            foreach (Insulator insulator in insulators) {
                OutgoingWire.Add(_plan, item, item.Position + insulator.Place - Vector2.one / 2f, way.normalized * step, insulator.Height, step * sag);
            }
        }

        // Ближайшее к нужному месту вдоль линии. Большие деревья линия уже убрала, молодое можно пересадить
        private FurniturePlan FindPlace(List<Vector2> way, float along, float reach, FurnitureType type) {
            // Мимо изгороди столб сдвигают и поперёк улицы
            float[] asides = type == FurnitureType.MidVoltagePole ? new[] { 0f, 1f, -1f, 2f, -2f, 3f, -3f, 4f, -4f, 5f, -5f } : new[] { 0f };
            FurnitureShape shape = FurnitureShapes.Get(type);
            float length = CityCurve.GetLength(way);
            // Между проводами другой линии опору ставят, только если больше негде
            foreach ((bool canClear, bool canCross) in new[] { (false, false), (true, false), (true, true) }) {
                for (float shift = 0f; shift < reach; shift += 2f) {
                    foreach (float place in new[] { along + shift, along - shift }.Where(p => p > 2f && p < length - 2f)) {
                        (Vector2 middle, Vector2 direction) = CityCurve.GetPoint(way, place);
                        foreach (Vector2 point in asides.Select(a => middle + Vector2.Perpendicular(direction) * a)) {
                            FurniturePlan item = new() { Type = type, Position = Vector2Int.RoundToInt(point - new Vector2(shape.Width - 1, shape.Depth - 1) / 2f) };
                            if (!item.Footprint.GetCells().All(c => IsFree(c, canClear)) || IsInTheWay(item, canClear) || !canCross && IsUnderWires(item)) {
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

        // Стоит под низкой линией: её провода прошли бы по обе стороны от столба
        private bool IsUnderWires(FurniturePlan item) {
            const float corridor = 2.6f;
            Vector2 place = item.Footprint.center - Vector2.one / 2f;
            return _plan.PowerLines.Any(l => l.House == null && !l.IsUnderground && (l.FromPole == null || l.FromPole.Type == FurnitureType.PowerPole) && CityCurve.IsNear(new List<Vector2> { l.GetGround(0f), l.GetGround(l.Part) }, place, corridor));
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

        // Place — где он нарисован, Height — на какой высоте над землёй на самом деле
        private readonly struct Insulator {
            public readonly Vector2 Place;
            public readonly float Height;

            public Insulator(float x, float y, float? height = null) {
                Place = new Vector2(x, y);
                Height = height ?? y;
            }
        }

        // Провода от столба до столба, до киоска или за край карты
        private class Span {
            public FurniturePlan From, To, Kiosk;
            public Vector2 Way;
        }
    }
}
