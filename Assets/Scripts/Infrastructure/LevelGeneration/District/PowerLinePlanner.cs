using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Электричество на улице: провода между столбами и ввод от столба к счётчику каждого частного дома
    public class PowerLinePlanner {
        // Рисунок столба: где на перекладине изоляторы, в клетках от левого нижнего угла
        private const float LeftInsulator = 0.16f, RightInsulator = 1.94f, InsulatorHeight = 14.5f;

        // Крюк на фасаде и дальний край крыши, за которым задняя стена
        private const float HookHeight = 5.5f, BackHookHeight = 7.4f;
        private const float MaxSpan = 130f, MaxDrop = 60f, Sag = 0.045f;

        // Частная улица: дома стоят вдоль неё
        private const float ToStreet = 45f;
        private const int MinHouses = 2;

        // Во сколько раз дальше обычного может быть от последнего столба до края карты
        private const float MaxGap = 1.5f;

        // Линии соседних улиц соединяют, если до столба напротив недалеко
        private const float MaxJoin = 90f;

        private readonly DistrictPlan _plan;
        private readonly Dictionary<FurniturePlan, RoadLine> _streets = new();
        private readonly Dictionary<FurniturePlan, NetworkNode> _poles = new();

        // Столбы, провода между ними и вводы частных домов
        public NetworkTree Network { get; } = new(NetworkKind.LowVoltage);

        public PowerLinePlanner(DistrictPlan plan) {
            _plan = plan;
        }

        // Частные дома питаются по воздуху, многоэтажки — кабелем под землёй
        public static bool HasPoles(DistrictPlan plan, RoadLine road) {
            if (!road.IsStreet || road.IsTrack) {
                return false;
            }

            return !road.HasSidewalks || plan.Houses.Count(h => h.Plan.IsPrivate && IsAt(h)) >= MinHouses && !plan.Houses.Any(h => h.Plan.IsApartments && IsAt(h));

            bool IsAt(PlacedHouse house) => CityCurve.GetNearest(road.Points, house.Area.center).distance < road.Reach + ToStreet;
        }

        public void ConnectAll(float distance) {
            foreach (RoadLine road in _plan.Roads.Where(r => HasPoles(_plan, r))) {
                ConnectPoles(road, distance);
            }

            foreach (PlacedHouse house in _plan.Houses.Where(h => h.Plan.IsPrivate)) {
                ConnectHouse(house);
            }
        }

        private void ConnectPoles(RoadLine road, float distance) {
            const float nearRoad = 4f;
            List<(FurniturePlan pole, float along)> poles = _plan.Objects.Where(o => o.Type == FurnitureType.PowerPole && !_streets.ContainsKey(o))
                .Select(o => (pole: o, near: CityCurve.GetNearest(road.Points, o.Position)))
                .Where(p => p.near.distance < road.Reach + nearRoad)
                .Select(p => (p.pole, p.near.along)).OrderBy(p => p.along).ToList();
            if (poles.Count == 0) {
                return;
            }

            poles.ForEach(p => {
                _streets[p.pole] = road;
                _poles[p.pole] = new NetworkNode { Type = NetworkNodeType.Pole, Kind = NetworkKind.LowVoltage, Object = p.pole, Position = p.pole.Position };
            });
            for (int i = 1; i < poles.Count; i++) {
                if (Vector2.Distance(poles[i - 1].pole.Position, poles[i].pole.Position) <= MaxSpan) {
                    Join(_poles[poles[i - 1].pole], _poles[poles[i].pole]);
                }
            }

            // За краем карты улица продолжается, и линия вместе с ней
            float length = CityCurve.GetLength(road.Points);
            float before = poles[0].along, after = length - poles[^1].along;
            // Если для следующих столбов места не нашлось, линия кончается на последнем и уходит только в ту сторону, где край рядом
            if (before < distance * MaxGap || before <= after) {
                AddOutgoing(poles[0].pole, poles[0].along - distance, false);
            }

            if (after < distance * MaxGap || after < before) {
                AddOutgoing(poles[^1].pole, poles[^1].along + distance, true);
            }

            void AddOutgoing(FurniturePlan last, float along, bool isForward) {
                Vector2 end = CityCurve.GetPoint(road.Points, isForward ? length : 0f).point;
                if (_plan.Area.Contains(Vector2Int.FloorToInt(end)) && end.x > nearRoad && end.y > nearRoad && end.x < _plan.Area.xMax - nearRoad && end.y < _plan.Area.yMax - nearRoad) {
                    return;
                }

                Vector2 pole = last.Position, here = CityCurve.GetPoint(road.Points, CityCurve.GetNearest(road.Points, pole).along).point, there = CityCurve.GetPoint(road.Points, Mathf.Clamp(along, 0f, length)).point;
                Vector2 to = pole + (there - here).normalized * distance;
                float inside = GetInsidePart(pole, to);
                foreach (Vector2 shift in GetInsulators()) {
                    OutgoingWire.Add(_plan, last, pole + shift, to - pole, InsulatorHeight, distance * Sag);
                }

                NetworkNode edge = new() { Type = NetworkNodeType.Edge, Kind = NetworkKind.LowVoltage, Position = Vector2.Lerp(pole, to, inside) };
                AddLink(edge, _poles[last]);
            }
        }

        private void Join(NetworkNode from, NetworkNode to) {
            AddSpan(from.Position, to.Position);
            AddLink(from, to);
        }

        private void AddLink(NetworkNode from, NetworkNode to) {
            Network.Add(from, to, new List<Vector2> { from.Position, to.Position }).IsOverhead = true;
        }

        // Провод от линии одной улицы к линии другой, пока одна из них ни к чему не подключена
        public void JoinLines(System.Func<HashSet<NetworkNode>, bool> isReady) {
            while (true) {
                List<HashSet<NetworkNode>> lines = Network.GetComponents().Where(l => l.Any(n => n.Type == NetworkNodeType.Pole)).ToList();
                // Одинокий столб в тупике тоже часть линии
                lines.AddRange(_poles.Values.Where(p => !lines.Any(l => l.Contains(p))).Select(p => new HashSet<NetworkNode> { p }));
                (NetworkNode from, NetworkNode to) = lines.Where(l => !isReady(l)).SelectMany(l => lines.Where(o => o != l).SelectMany(o => GetPoles(l).SelectMany(a => GetPoles(o).Select(b => (a, b)))))
                    .Where(p => Vector2.Distance(p.a.Position, p.b.Position) < MaxJoin && !_plan.Houses.Any(h => IsCrossing(p.a.Position, p.b.Position, h.Area)))
                    .OrderBy(p => IsAtHighPole(p.a.Position, p.b.Position)).ThenBy(p => (p.a.Position - p.b.Position).sqrMagnitude).FirstOrDefault();
                if (from == null) {
                    return;
                }

                Join(from, to);
            }

            static IEnumerable<NetworkNode> GetPoles(HashSet<NetworkNode> line) => line.Where(n => n.Type == NetworkNodeType.Pole);
        }

        // Опора 10 кВ оказалась бы между проводами
        private bool IsAtHighPole(Vector2 from, Vector2 to) {
            const float corridor = 2.6f;
            return _plan.Objects.Any(o => o.Type == FurnitureType.MidVoltagePole && CityCurve.IsNear(new List<Vector2> { from, to }, o.Footprint.center - Vector2.one / 2f, corridor));
        }

        // Столб, к которому не пришёл ни один провод, никому не нужен
        public void RemoveLonePoles() => _plan.RemoveObjects(o => o.Type == FurnitureType.PowerPole && !(_poles.TryGetValue(o, out NetworkNode node) && Network.Nodes.Contains(node)));

        // Какая часть пролёта ещё над картой
        private float GetInsidePart(Vector2 from, Vector2 to) {
            const int steps = 200;
            for (int i = 1; i <= steps; i++) {
                if (!_plan.Area.Contains(Vector2Int.RoundToInt(Vector2.Lerp(from, to, i / (float)steps)))) {
                    return (i - 1) / (float)steps;
                }
            }

            return 1f;
        }

        private void AddSpan(Vector2 from, Vector2 to) {
            foreach (Vector2 shift in GetInsulators()) {
                _plan.PowerLines.Add(new StreetLine { From = from + shift, To = to + shift, Sag = Vector2.Distance(from, to) * Sag, Part = 1f, FromHeight = InsulatorHeight, ToHeight = InsulatorHeight });
            }
        }

        private static IEnumerable<Vector2> GetInsulators() => new[] { LeftInsulator, RightInsulator }.Select(i => new Vector2(i - 0.5f, InsulatorHeight - 0.5f));

        private void ConnectHouse(PlacedHouse house) {
            if (house.Plan.Inlets.Find(i => i.Kind == NetworkKind.LowVoltage) is not { } inlet) {
                return;
            }

            Vector2Int cell = house.Position + inlet.Position;
            float height = house.IsStreetOnNorth ? BackHookHeight + house.Lift : HookHeight;
            Vector2 hook = new(cell.x, cell.y - 0.5f + height);
            foreach (FurniturePlan pole in _plan.Objects.Where(o => o.Type == FurnitureType.PowerPole).OrderBy(o => (o.Position - cell).sqrMagnitude)) {
                float distance = Vector2.Distance(pole.Position, cell);
                if (distance > MaxDrop) {
                    break;
                }

                bool isAboveOthers = _plan.Houses.Any(h => h != house && IsCrossing(pole.Position, cell, h.Area));
                if (!isAboveOthers) {
                    float insulator = pole.Position.x < cell.x ? RightInsulator : LeftInsulator;
                    StreetLine drop = new() { From = pole.Position + new Vector2(insulator - 0.5f, InsulatorHeight - 0.5f), To = hook, Sag = distance * Sag, Part = 1f, House = house, FromHeight = InsulatorHeight, ToHeight = height };
                    if (!house.IsStreetOnNorth) {
                        AvoidDoor(drop, house, inlet.Position);
                    }

                    _plan.PowerLines.Add(drop);
                    if (!_poles.TryGetValue(pole, out NetworkNode node)) {
                        _poles[pole] = node = new NetworkNode { Type = NetworkNodeType.Pole, Kind = NetworkKind.LowVoltage, Object = pole, Position = pole.Position };
                    }

                    AddLink(node, new NetworkNode { Type = NetworkNodeType.Inlet, Kind = NetworkKind.LowVoltage, House = house, Position = cell });
                    return;
                }
            }

            // Столба рядом нет: кабель лежит под землёй, и видно его только в линзе
            if (house.Plan.WallItems.Find(i => i.Type == WallItemType.ElectricMeter) is { } box) {
                box.Type = WallItemType.ElectricMeterInGround;
            }
        }

        // Провод не висит поперёк входа: если прямо к счётчику он прошёл бы перед дверью, крюк стоит дальше по фасаду, а от него кабель идёт по стене
        private static void AvoidDoor(StreetLine drop, PlacedHouse house, Vector2Int meter) {
            Vector2 straight = drop.To;
            if (!IsAtDoor()) {
                return;
            }

            foreach (int shift in GetFacade(house.Plan, meter, Vector2Int.left).Concat(GetFacade(house.Plan, meter, Vector2Int.right)).OrderBy(Mathf.Abs)) {
                drop.To = straight + Vector2.right * shift;
                if (!IsAtDoor()) {
                    drop.Meter = straight;
                    return;
                }
            }

            drop.To = straight;

            bool IsAtDoor() {
                const int steps = 100, porch = 3;
                const float door = 4f, aside = 0.5f;
                return house.Plan.Passages.Where(p => p.IsEntrance).Any(p => {
                    Vector2 corner = house.Position + p.Area.min - Vector2.one / 2f;
                    Rect area = new(corner.x - aside, corner.y - porch, p.Area.width + 2f * aside, porch + door);
                    return Enumerable.Range(0, steps + 1).Any(i => area.Contains(drop.GetPoint(i / (float)steps)));
                });
            }
        }

        // На сколько клеток в эту сторону от счётчика тянется тот же фасад, без самого угла
        private static IEnumerable<int> GetFacade(HousePlan plan, Vector2Int meter, Vector2Int step) {
            for (int i = 1; IsFacade(i + 1); i++) {
                yield return i * step.x;
            }

            bool IsFacade(int along) => plan.IsInside(meter + step * along) && !plan.IsInside(meter + step * along + Vector2Int.down);
        }

        private static bool IsCrossing(Vector2 from, Vector2 to, RectInt area) {
            const int steps = 60;
            for (int i = 0; i <= steps; i++) {
                if (area.Contains(Vector2Int.RoundToInt(Vector2.Lerp(from, to, i / (float)steps)))) {
                    return true;
                }
            }

            return false;
        }
    }
}
