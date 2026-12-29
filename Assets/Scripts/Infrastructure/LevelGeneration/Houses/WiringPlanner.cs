using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Проводка отдельного дома, как её делают на самом деле: с улицы провод приходит к счётчику на стене, от него к щитку у входа,
    // оттуда внутри стен к розеткам и лампам
    public class WiringPlanner {
        // Середина фонаря у крыльца над полом
        private const float PorchLampHeight = 2.56f;

        private readonly HousePlan _plan;
        private readonly WallSpace _space;
        private readonly RoomWiring _rooms;

        // У дома, чья улица позади, провод с неё приходит к задней стене, и счётчика отсюда не видно
        private readonly bool _isStreetOnNorth;

        public WiringPlanner(HousePlan plan, bool isStreetOnNorth, bool isUpper) {
            _plan = plan;
            _isStreetOnNorth = isStreetOnNorth;
            _space = new WallSpace(plan);
            // Весь второй этаж на одном автомате
            _rooms = new RoomWiring(plan, _space, onlyCircuit: isUpper ? Circuits.Upper : null);
        }

        // До картин и полок: щитку место нужнее
        public void HangPanel() {
            PassagePlan entrance = _plan.Passages.Find(p => p.IsEntrance && !_plan.IsWorkshopEntrance(p));
            if (BoardPlaces.FindPanel(_plan, _space, entrance, false) is { } place) {
                _plan.WallItems.Add(new WallItemPlan { Type = WallItemType.ElectricPanel, Position = place });
            }
        }

        // Когда вся мебель и всё навесное на местах
        public void PlanWires() {
            _plan.Wiring = _rooms.Wiring;
            if (_plan.WallItems.Find(i => i.Type == WallItemType.ElectricPanel) is { } panel) {
                _rooms.AddPoint(WirePointType.Panel, panel.Position, RoomWiring.GetMiddle(panel.Type), true, Circuits.Street);
                HangMeter(panel.Position);
            }

            foreach (Vector2Int lamp in GetPorchLamps(_plan, _isStreetOnNorth)) {
                _rooms.AddPoint(WirePointType.WallLamp, lamp, PorchLampHeight, false, Circuits.Lamps);
            }

            _rooms.PlanPoints();
        }

        // Фонари справа от входов, если вход смотрит на нас
        public static IEnumerable<Vector2Int> GetPorchLamps(HousePlan plan, bool isStreetOnNorth) {
            return isStreetOnNorth ? Enumerable.Empty<Vector2Int>() : plan.Passages.Where(p => p.IsEntrance).Select(p => p.Area.position + Vector2Int.right * p.Area.width);
        }

        // Стояк идёт там, где стены обоих этажей друг над другом, ближе к щитку. Лестницу он обходит
        public static void AddRiser(HousePlan lower, HousePlan upper) {
            WirePoint panel = lower.Wiring.Points.Find(p => p.Type == WirePointType.Panel);
            List<WirePoint> points = lower.Wiring.Points.Concat(upper.Wiring.Points).ToList();
            Vector2Int riser = lower.Walls.Where(w => upper.Walls.Contains(w) && !points.Any(p => IsTooClose(p, w))).OrderBy(w => lower.IsUnderWindow(w) || upper.IsUnderWindow(w)).ThenBy(w => (w - panel.Position).sqrMagnitude).ThenBy(w => w.x).ThenBy(w => w.y).First();
            // Снизу он уходит в потолок, наверху выходит из пола
            lower.Wiring.Points.Add(new WirePoint { Type = WirePointType.Riser, Position = riser, Height = WiringPlan.RunHeight, Circuit = Circuits.Upper });
            upper.Wiring.Points.Add(new WirePoint { Type = WirePointType.Riser, Position = riser, Circuit = Circuits.Upper });
        }

        // Значки в линзе не должны закрывать друг друга, а ящики шириной почти с клетку
        private static bool IsTooClose(WirePoint point, Vector2Int cell) {
            return (point.Position - cell).sqrMagnitude <= (point.Type is WirePointType.Panel or WirePointType.Meter ? 1 : 0);
        }

        public void ConnectAll() {
            List<WirePoint> points = _rooms.Wiring.Points;
            WirePoint source = points.Find(p => p.Type == WirePointType.Panel) ?? points.Find(p => p.Type == WirePointType.Riser);
            if (source != null) {
                _rooms.Connect(source, new WallRouter(_plan, _rooms.Wiring.Wires, source.Position, _ => 1f));
            }
        }

        // Счётчик на фасаде напротив щитка. Если там окна и двери, то на ближайшем свободном месте
        private void HangMeter(Vector2Int panel) {
            const float gap = 0.3f;
            List<Vector2Int> facade = _isStreetOnNorth ? new List<Vector2Int>() : _plan.Walls.Where(w => _space.IsFreeOutside(WallItemType.ElectricMeter, w, gap) && !IsAtPorch(w)).ToList();
            if (facade.Count == 0) {
                const int toPanel = 3;
                Vector2Int outside = _isStreetOnNorth ? Vector2Int.up : Vector2Int.down;
                Vector2Int outer = _plan.Walls.Where(w => w != panel && !_plan.IsInside(w + outside)).OrderBy(w => IsNearPassage(w) || (w - panel).sqrMagnitude < toPanel * toPanel).ThenBy(w => (w - panel).sqrMagnitude).ThenBy(w => w.x).ThenBy(w => w.y).First();
                _rooms.AddPoint(WirePointType.Meter, outer, WallItemShapes.Get(WallItemType.ElectricMeter).Bottom, false, Circuits.Street);
                return;
            }

            Vector2Int place = facade.OrderBy(IsCorner).ThenBy(w => (w - panel).sqrMagnitude).ThenBy(w => w.x).First();
            _plan.WallItems.Add(new WallItemPlan { Type = WallItemType.ElectricMeter, Position = place });
            _rooms.AddPoint(WirePointType.Meter, place, WallItemShapes.Get(WallItemType.ElectricMeter).Bottom, true, Circuits.Street);
        }

        // Кабель от счётчика поднимается в соседней клетке, а в проёме ему держаться не на чем
        private bool IsNearPassage(Vector2Int wall) {
            const int gap = 2;
            return Enumerable.Range(-gap, gap * 2 + 1).Any(x => !_plan.Walls.Contains(wall + Vector2Int.right * x));
        }

        private bool IsCorner(Vector2Int wall) {
            return new[] { Vector2Int.left, Vector2Int.right }.Any(s => !_plan.Walls.Contains(wall + s) && !_plan.IsPassage(wall + s));
        }

        // У двери висят фонарь и номер дома, а на столбах держится козырёк
        private bool IsAtPorch(Vector2Int wall) {
            const int toNumber = 5, toLamp = 2;
            return _plan.Passages.Any(p => p.IsEntrance && p.Area.y == wall.y && wall.x >= p.Area.xMin - toNumber && wall.x < p.Area.xMax + toLamp);
        }
    }
}
