using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Электричество на улице: провода между столбами и ввод от столба к счётчику каждого частного дома
    public class PowerLinePlanner {
        // Рисунок столба: где на перекладине изоляторы, в клетках от левого нижнего угла
        private const float LeftInsulator = 0.16f, RightInsulator = 1.94f, InsulatorHeight = 14.5f;

        // Крюк на фасаде и дальний край крыши, за которым задняя стена
        private const float HookHeight = 4.5f, BackHookHeight = 7.4f;
        // Изолятор чуть правее середины клетки
        private const float HookShift = 2f / 32f;
        private const float MaxSpan = 130f, MaxDrop = 60f, Sag = 0.045f;

        // Частная улица: дома стоят вдоль неё
        private const float ToStreet = 45f;
        private const int MinHouses = 2;
        private const float ToTrench = 2f, ToMain = 1.5f;

        private readonly DistrictPlan _plan;
        private readonly Dictionary<FurniturePlan, RoadLine> _streets = new();
        private readonly Dictionary<RoadLine, List<Vector2>> _mains = new();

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

            foreach (PlacedHouse house in _plan.Houses.Where(h => h.Plan.Wiring != null)) {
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

            poles.ForEach(p => _streets[p.pole] = road);
            for (int i = 1; i < poles.Count; i++) {
                Vector2 from = poles[i - 1].pole.Position, to = poles[i].pole.Position;
                if (Vector2.Distance(from, to) <= MaxSpan) {
                    AddSpan(from, to, 1f);
                }
            }

            // За краем карты улица продолжается, и линия вместе с ней
            float length = CityCurve.GetLength(road.Points);
            AddOutgoing(poles[0].pole.Position, poles[0].along - distance, false);
            AddOutgoing(poles[^1].pole.Position, poles[^1].along + distance, true);

            void AddOutgoing(Vector2 pole, float along, bool isForward) {
                Vector2 end = CityCurve.GetPoint(road.Points, isForward ? length : 0f).point;
                if (_plan.Area.Contains(Vector2Int.FloorToInt(end)) && end.x > nearRoad && end.y > nearRoad && end.x < _plan.Area.xMax - nearRoad && end.y < _plan.Area.yMax - nearRoad) {
                    return;
                }

                Vector2 here = GetNearest(road.Points, pole), there = CityCurve.GetPoint(road.Points, Mathf.Clamp(along, 0f, length)).point;
                Vector2 to = pole + (there - here).normalized * distance;
                AddSpan(pole, to, GetInsidePart(pole, to));
            }
        }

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

        private void AddSpan(Vector2 from, Vector2 to, float part) {
            foreach (float insulator in new[] { LeftInsulator, RightInsulator }) {
                Vector2 shift = new(insulator - 0.5f, InsulatorHeight - 0.5f);
                _plan.PowerLines.Add(new PowerLine { From = from + shift, To = to + shift, Sag = Vector2.Distance(from, to) * Sag, Part = part });
            }
        }

        private void ConnectHouse(PlacedHouse house) {
            WirePoint meter = house.Plan.Wiring.Points.Find(p => p.Type == WirePointType.Meter);
            if (meter == null) {
                return;
            }

            Vector2Int cell = house.Position + meter.Position;
            float height = house.IsStreetOnNorth ? BackHookHeight + house.Lift : HookHeight;
            Vector2 hook = new(cell.x + HookShift, cell.y - 0.5f + height);
            foreach (FurniturePlan pole in _plan.Objects.Where(o => o.Type == FurnitureType.PowerPole).OrderBy(o => (o.Position - cell).sqrMagnitude)) {
                float distance = Vector2.Distance(pole.Position, cell);
                if (distance > MaxDrop) {
                    break;
                }

                bool isAboveOthers = _plan.Houses.Any(h => h != house && IsCrossing(pole.Position, cell, h.Area));
                if (!isAboveOthers) {
                    float insulator = pole.Position.x < cell.x ? RightInsulator : LeftInsulator;
                    _plan.PowerLines.Add(new PowerLine { From = pole.Position + new Vector2(insulator - 0.5f, InsulatorHeight - 0.5f), To = hook, Sag = distance * Sag, Part = 1f, House = house });
                    return;
                }
            }

            // Столба рядом нет: кабель лежит под землёй, и видно его только в линзе
            RoadLine street = _plan.Roads.Where(r => r.IsStreet && !r.IsTrack).OrderBy(r => CityCurve.GetNearest(r.Points, cell).distance).FirstOrDefault();
            if (street != null) {
                // Траншея идёт перед домом, а не под его стеной, и к счётчику поворачивает у фасада
                Vector2 turn = cell + (house.IsStreetOnNorth ? Vector2.up : Vector2.down) * ToTrench;
                List<Vector2> main = LayMain(street, turn);
                AddUnderground(GetNearest(main, turn), turn, house);
                AddUnderground(turn, cell, house);
                if (house.Plan.WallItems.Find(i => i.Type == WallItemType.ElectricMeter) is { } box) {
                    box.Type = WallItemType.ElectricMeterInGround;
                }
            }
        }

        // Общий кабель лежит вдоль улицы у края дороги, от него расходятся вводы
        private List<Vector2> LayMain(RoadLine street, Vector2 house) {
            if (_mains.TryGetValue(street, out List<Vector2> main)) {
                return main;
            }

            (Vector2 near, Vector2 along) = CityCurve.GetPoint(street.Points, CityCurve.GetNearest(street.Points, house).along);
            float side = Mathf.Sign(Vector2.Dot(Vector2.Perpendicular(along), house - near)) * (street.Width / 2f + ToMain);
            _mains[street] = main = new List<Vector2>();
            for (int i = 0; i < street.Points.Count; i++) {
                Vector2 direction = street.Points[Mathf.Min(i + 1, street.Points.Count - 1)] - street.Points[Mathf.Max(i - 1, 0)];
                main.Add(street.Points[i] + Vector2.Perpendicular(direction.normalized) * side);
                if (i > 0) {
                    AddUnderground(main[i - 1], main[i], null);
                }
            }

            return main;
        }

        private void AddUnderground(Vector2 from, Vector2 to, PlacedHouse house) {
            _plan.PowerLines.Add(new PowerLine { From = from, To = to, Part = 1f, House = house, IsUnderground = true });
        }

        private static Vector2 GetNearest(IReadOnlyList<Vector2> points, Vector2 to) {
            return CityCurve.GetPoint(points, CityCurve.GetNearest(points, to).along).point;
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

    // Провод на улице, концы — там, где они нарисованы на экране
    public class PowerLine {
        public Vector2 From, To;
        public float Sag;

        // До какой доли длины провод нарисован: дальше кончается карта
        public float Part;

        // Чей это ввод. Пусто у проводов между столбами
        public PlacedHouse House;
        public bool IsUnderground;

        public Vector2 GetPoint(float part) => Vector2.Lerp(From, To, part) + Vector2.down * (4f * Sag * part * (1f - part));
    }
}
