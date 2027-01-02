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

        // Линии соседних улиц соединяют, если до столба напротив недалеко
        private const float MaxJoin = 90f;

        private readonly DistrictPlan _plan;
        private readonly Dictionary<FurniturePlan, NetworkNode> _poles = new();

        // Столбы, провода между ними и вводы частных домов
        public NetworkTree Network { get; }

        public PowerLinePlanner(DistrictPlan plan, NetworkTree network = null) {
            _plan = plan;
            Network = network ?? new NetworkTree(NetworkKind.LowVoltage);
        }

        // Частные дома питаются по воздуху, многоэтажки — кабелем под землёй
        public static bool HasPoles(DistrictPlan plan, RoadLine road) {
            if (!road.IsStreet || road.IsTrack) {
                return false;
            }

            return !road.HasSidewalks || plan.Houses.Count(h => h.Plan.IsPrivate && IsAt(h)) >= MinHouses && !plan.Houses.Any(h => h.Plan.IsApartments && IsAt(h));

            bool IsAt(PlacedHouse house) => CityCurve.GetNearest(road.Points, house.Area.center).distance < road.Reach + ToStreet;
        }

        public IEnumerable<NetworkNode> Poles => _poles.Values;

        public void ConnectHouses() {
            foreach (PlacedHouse house in _plan.Houses.Where(h => h.Plan.IsPrivate)) {
                ConnectHouse(house);
            }
        }

        // Провода вдоль одной улицы. Через перекрёсток их протянут при сборке карты
        public void ConnectStreet(RoadLine road) {
            const float nearRoad = 4f;
            List<(FurniturePlan pole, float along)> poles = _plan.Objects.Where(o => o.Type == FurnitureType.PowerPole && o.Id == 0)
                .Select(o => (pole: o, near: CityCurve.GetNearest(road.Points, o.Position)))
                .Where(p => p.near.distance < road.Reach + nearRoad)
                .Select(p => (p.pole, p.near.along)).OrderBy(p => p.along).ToList();
            if (poles.Count == 0) {
                return;
            }

            poles.ForEach(p => {
                _poles[p.pole] = new NetworkNode { Type = NetworkNodeType.Pole, Kind = NetworkKind.LowVoltage, Object = p.pole, Position = p.pole.Position };
            });
            for (int i = 1; i < poles.Count; i++) {
                if (Vector2.Distance(poles[i - 1].pole.Position, poles[i].pole.Position) <= MaxSpan) {
                    Join(_poles[poles[i - 1].pole], _poles[poles[i].pole]);
                }
            }
        }

        private void Join(NetworkNode from, NetworkNode to) {
            AddSpan(from.Position, to.Position);
            AddLink(from, to);
        }

        private void AddLink(NetworkNode from, NetworkNode to) {
            Network.Add(from, to, new List<Vector2> { from.Position, to.Position }).IsOverhead = true;
        }

        // Провод над перекрёстком от линии одной улицы к линии другой. Одинокий столб в тупике тоже линия
        public void JoinLines() {
            while (true) {
                List<List<NetworkNode>> lines = Network.GetComponents().Select(l => l.Where(n => n.Type == NetworkNodeType.Pole).ToList()).Where(l => l.Count > 0).ToList();
                (NetworkNode from, NetworkNode to) = lines.SelectMany((l, i) => lines.Skip(i + 1).SelectMany(o => l.SelectMany(a => o.Select(b => (a, b)))))
                    .Where(p => Vector2.Distance(p.a.Position, p.b.Position) < MaxJoin && !_plan.Houses.Any(h => IsCrossing(p.a.Position, p.b.Position, h.Area)))
                    .OrderBy(p => IsAtHighPole(p.a.Position, p.b.Position)).ThenBy(p => (p.a.Position - p.b.Position).sqrMagnitude).FirstOrDefault();
                if (from == null) {
                    return;
                }

                Join(from, to);
            }
        }

        // Дальше по городу улица продолжается, и линия вместе с ней
        public void AddEdge(NetworkNode pole, Vector2 place) {
            const float step = 56f;
            foreach (Vector2 shift in GetInsulators()) {
                OutgoingWire.Add(_plan, pole.Object, pole.Position + shift, (place - pole.Position).normalized * step, InsulatorHeight, step * Sag);
            }

            AddLink(new NetworkNode { Type = NetworkNodeType.Edge, Kind = NetworkKind.LowVoltage, Position = place }, pole);
        }

        // Опора 10 кВ оказалась бы между проводами
        private bool IsAtHighPole(Vector2 from, Vector2 to) {
            const float corridor = 2.6f;
            return _plan.Objects.Any(o => o.Type == FurnitureType.MidVoltagePole && CityCurve.IsNear(new List<Vector2> { from, to }, o.Footprint.center - Vector2.one / 2f, corridor));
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
