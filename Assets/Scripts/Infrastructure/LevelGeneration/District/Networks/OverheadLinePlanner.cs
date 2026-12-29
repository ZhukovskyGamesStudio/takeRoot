using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Высокие линии: 10 кВ на бетонных столбах до железного киоска и 110 кВ на решётчатых опорах через всю клетку
    public class OverheadLinePlanner {
        private const float PoleStep = 104f, TowerStep = 240f, MidSag = 0.03f, HighSag = 0.035f;

        // Где на рисунках изоляторы, в клетках от левого нижнего угла места
        private static readonly Vector2[] PoleInsulators = { new(-0.13f, 16.5f), new(1f, 16.8f), new(2.12f, 16.5f) };
        private static readonly Vector2[] TowerInsulators = { new(-1.13f, 20.9f), new(7.13f, 20.9f), new(-3.69f, 25.5f), new(9.69f, 25.5f), new(-1.13f, 30.1f), new(7.13f, 30.1f) };

        // Ввод на крыше киоска
        private static readonly Vector2 KioskInsulator = new(2.5f, 8.6f);

        private readonly DistrictPlan _plan;

        public OverheadLinePlanner(DistrictPlan plan) {
            _plan = plan;
        }

        // Столбы по другую сторону улицы от обычных. От края карты, откуда приходит линия, до киоска
        public NetworkTree AddMidVoltage(RoadLine road, NetworkNode kiosk, bool isFedFromEnd) {
            const float aside = 1.6f, toEdge = 14f;
            NetworkTree tree = new(NetworkKind.MidVoltage);
            List<Vector2> way = StreetMain.Cut(CityCurve.Shift(road.Points, -(road.Reach + aside)), _plan.Area).OrderBy(p => CityCurve.GetNearest(p.Points, kiosk.Position).distance).FirstOrDefault()?.Points;
            if (way == null) {
                return tree;
            }

            if (isFedFromEnd) {
                way.Reverse();
            }

            float end = Mathf.Max(toEdge, CityCurve.GetNearest(way, kiosk.Position).along);
            NetworkNode previous = new() { Type = NetworkNodeType.Edge, Kind = NetworkKind.MidVoltage, Position = way[0], IsSource = true };
            tree.Roots.Add(previous);
            int spans = Mathf.Max(1, Mathf.RoundToInt((end - toEdge) / PoleStep));
            foreach (float along in Enumerable.Range(0, spans + 1).Select(i => Mathf.Lerp(toEdge, end, i / (float)spans)).Distinct()) {
                if (FindPlace(way, along, PoleStep / 3f, FurnitureType.MidVoltagePole) is not { } item) {
                    continue;
                }

                previous = Join(tree, previous, item, PoleInsulators, MidSag);
            }

            FurniturePlan last = previous.Object;
            if (last != null) {
                foreach (Vector2 insulator in PoleInsulators) {
                    Vector2 from = last.Position + insulator, to = kiosk.Object.Position + KioskInsulator + Vector2.right * (insulator.x - 1f) * 0.6f;
                    AddWire(from, to, Vector2.Distance(from, to) * MidSag, 1f);
                }
            }

            tree.Add(previous, kiosk, new List<Vector2> { previous.Position, kiosk.Position }).IsOverhead = true;
            return tree;
        }

        // Опоры стоят там, где нашлось место, провода прямые. Под ними остаются только кусты и молодые деревца
        public NetworkTree AddHighVoltage(List<Vector2> points) {
            const float corridor = 11f, firstTower = 60f;
            NetworkTree tree = new(NetworkKind.HighVoltage);
            foreach (StreetMain part in StreetMain.Cut(points, _plan.Area)) {
                float length = CityCurve.GetLength(part.Points);
                NetworkNode previous = new() { Type = NetworkNodeType.Edge, Kind = NetworkKind.HighVoltage, Position = part.Points[0], IsSource = true };
                tree.Roots.Add(previous);
                _plan.RemoveObjects(o => o.Type is FurnitureType.RegularTree or FurnitureType.Birch && CityCurve.IsNear(part.Points, o.Position, corridor));
                for (float along = Mathf.Min(firstTower, length / 2f); along < length; along += TowerStep) {
                    if (FindPlace(part.Points, along, TowerStep / 4f, FurnitureType.HighVoltageTower) is { } item) {
                        previous = Join(tree, previous, item, TowerInsulators, HighSag);
                    }
                }

                NetworkNode edge = new() { Type = NetworkNodeType.Edge, Kind = NetworkKind.HighVoltage, Position = part.Points[^1] };
                tree.Add(previous, edge, new List<Vector2> { previous.Position, edge.Position }).IsOverhead = true;
                if (previous.Object != null) {
                    AddOutgoing(previous.Object, edge.Position, TowerInsulators, HighSag);
                }
            }

            return tree;
        }

        private NetworkNode Join(NetworkTree tree, NetworkNode previous, FurniturePlan item, Vector2[] insulators, float sag) {
            NetworkNode node = new() { Type = NetworkNodeType.Pole, Kind = tree.Kind, Object = item, Position = item.Footprint.center - Vector2.one / 2f };
            tree.Add(previous, node, new List<Vector2> { previous.Position, node.Position }).IsOverhead = true;
            if (previous.Object == null) {
                AddOutgoing(item, previous.Position, insulators, sag);
                return node;
            }

            foreach (Vector2 insulator in insulators) {
                Vector2 from = previous.Object.Position + insulator, to = item.Position + insulator;
                AddWire(from, to, Vector2.Distance(from, to) * sag, 1f);
            }

            return node;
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
            FurnitureShape shape = FurnitureShapes.Get(type);
            float length = CityCurve.GetLength(way);
            foreach (bool canClear in new[] { false, true }) {
                for (float shift = 0f; shift < reach; shift += 2f) {
                    foreach (float place in new[] { along + shift, along - shift }.Where(p => p > 2f && p < length - 2f)) {
                        Vector2 point = CityCurve.GetPoint(way, place).point;
                        FurniturePlan item = new() { Type = type, Position = Vector2Int.RoundToInt(point - new Vector2(shape.Width - 1, shape.Depth - 1) / 2f) };
                        if (!item.Footprint.GetCells().All(c => IsFree(c, canClear)) || IsInTheWay(item)) {
                            continue;
                        }

                        _plan.RemoveObjects(o => IsPlant(o) && o.Footprint.Overlaps(item.Footprint));
                        _plan.AddObject(item);
                        return item;
                    }
                }
            }

            return null;
        }

        private static bool IsPlant(FurniturePlan item) => item.Type is FurnitureType.RegularTree or FurnitureType.Birch or FurnitureType.YoungTree or FurnitureType.Bush;

        private bool IsFree(Vector2Int cell, bool canClear) => _plan.IsFree(cell) || canClear && _plan.Area.Contains(cell) && !_plan.IsBuilt(cell) && _plan.Objects.Any(o => IsPlant(o) && o.Footprint.Contains(cell));

        // За крышей от столба видна одна верхушка, перед дверью он мешает ходить, а вплотную к другому столбу сливается с ним
        private bool IsInTheWay(FurniturePlan item) {
            const int approach = 10, apart = 5;
            RectInt area = item.Footprint;
            return _plan.Houses.Any(h => h.Drawn.Overlaps(area) || h.Plan.Passages.Any(p => p.IsEntrance && new RectInt(h.Position.x + p.Area.xMin - 1, h.Position.y + p.Area.yMin - approach, p.Area.width + 2, approach).Overlaps(area))) ||
                   _plan.IsTouchingPavilion(area) || _plan.Playgrounds.Concat(_plan.Surfaces).Any(area.Overlaps) ||
                   _plan.Objects.Any(o => o.Type is FurnitureType.PowerPole or FurnitureType.Lamppost or FurnitureType.TallLamp or FurnitureType.MidVoltagePole && (o.Position - item.Position).sqrMagnitude < apart * apart);
        }
    }
}
