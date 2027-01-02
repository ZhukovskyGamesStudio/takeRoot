using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Ток в доме с подъездами: ввод у первого подъезда, вводный щит, под полом кабели к стояку каждой секции, на площадке щит этажа,
    // от него свой кабель в каждую квартиру к щитку у входа, а дальше всё как в частном доме
    public class ApartmentPowerPlanner {
        // По подъезду провод квартиры идёт только до щита этажа
        private const float CommonWallCost = 2f;

        private readonly HousePlan _house;
        private readonly List<StoreyParts> _storeys;

        public ApartmentPowerPlanner(HousePlan house) {
            _house = house;
            _storeys = house.AllStoreys.Select(s => new StoreyParts(s)).ToList();
        }

        public void PlanAll() {
            foreach (StoreyParts storey in _storeys) {
                storey.Plan.Wiring = new WiringPlan();
                storey.Plan.Wiring.Flats[0] = new WiringPlan();
            }

            BoardPlace main = HangMainBoard();
            List<BoardColumn> columns = Enumerable.Range(0, _storeys[0].Commons.Count).Select(s => PlanSection(s, main)).ToList();
            LayUnderFloor(main, columns);
            foreach (StoreyParts storey in _storeys) {
                HashSet<Vector2Int> taken = storey.Plan.Wiring.Flats[0].Points.Select(p => p.Position).ToHashSet();
                int number = _storeys.IndexOf(storey);
                foreach (HousePart flat in storey.Flats) {
                    storey.Plan.Wiring.Flats[flat.Flat] = PlanFlat(storey, flat, columns[flat.Section].Boards[number].Position, taken);
                }

                foreach (WiringPlan part in storey.Plan.Wiring.Flats.Values) {
                    storey.Plan.Wiring.Merge(part);
                }
            }
        }

        private BoardPlace HangMainBoard() {
            HousePart common = _storeys[0].Commons[0];
            Vector2 door = common.Plan.Passages.Find(p => p.IsEntrance).Area.center;
            BoardPlace place = FindPlaces(common, WallItemType.MainBoard).Concat(FindOnFacade())
                .OrderBy(p => (p.Position - door).magnitude + p.Cost).ThenBy(p => p.Position.x).ThenBy(p => p.Position.y).First();
            Hang(_storeys[0], common, WallItemType.MainBoard, place);
            _house.Wiring.Flats[0].Points.Add(new WirePoint { Type = WirePointType.MainBoard, Position = place.Position, Height = RoomWiring.GetMiddle(WallItemType.MainBoard), IsSeen = place.IsSeen, Circuit = Circuits.Street });
            return place;
        }

        // В шахте лифта щит не вешают
        private static IEnumerable<BoardPlace> FindPlaces(HousePart common, WallItemType type) {
            WallSpace space = new(common.Plan);
            return common.Plan.Rooms.Where(r => r.Type != RoomType.LiftShaft).SelectMany(r => BoardPlaces.Find(common.Plan, space, r, type));
        }

        // В маленьком подъезде всю дальнюю стену закрывает лестница. Тогда вводной шкаф стоит снаружи, в стороне от козырька и номера дома
        private IEnumerable<BoardPlace> FindOnFacade() {
            const float gap = 0.3f, cost = 4f;
            const int toNumber = 7, toLamp = 3;
            RectInt door = _storeys[0].Commons[0].Plan.Passages.Find(p => p.IsEntrance).Area;
            WallSpace space = new(_house);
            return _house.IsEndOn || _house.IsFromBehind ? Enumerable.Empty<BoardPlace>() : _house.Walls.Where(w => w.y == 0 && w.x < _house.SectionLength && (w.x <= door.xMin - toNumber || w.x >= door.xMax + toLamp) && space.IsFreeOutside(WallItemType.MainBoard, w, gap))
                .Select(w => new BoardPlace(w, WallItemShapes.Get(WallItemType.MainBoard).Width, true, cost));
        }

        private BoardColumn PlanSection(int section, BoardPlace main) {
            List<HousePart> commons = _storeys.Select(s => s.Commons[section]).ToList();
            List<List<BoardPlace>> places = commons.Select((c, i) => FindPlaces(c, WallItemType.FloorBoard).Where(p => i > 0 || !IsOver(main, p)).ToList()).ToList();
            // Кабель от вводного щита уходит вдоль дома в одну сторону, а ввод приходит с другой
            int mainAlong = StoreyParts.GetAlong(_house, main.Position);
            BoardColumn column = BoardColumn.Pick(commons.Select(c => c.Plan).ToList(), commons[0].Plan.Walls, places, main.IsOver, w => StoreyParts.GetAlong(_house, w) < mainAlong ? 2f : 0f);
            for (int i = 0; i < commons.Count; i++) {
                Hang(_storeys[i], commons[i], WallItemType.FloorBoard, column.Boards[i]);
                ConnectCommon(_storeys[i], commons[i], column, i);
            }

            return column;
        }

        private static bool IsOver(BoardPlace main, BoardPlace place) {
            return Enumerable.Range(0, place.Width).Any(x => main.IsOver(place.Position + Vector2Int.right * x));
        }

        private static void Hang(StoreyParts storey, HousePart part, WallItemType type, BoardPlace place) {
            if (place.IsSeen) {
                part.Plan.WallItems.Add(new WallItemPlan { Type = type, Position = place.Position });
                part.ReturnItems(storey.Plan);
            }
        }

        // Свет в подъезде и лифт питаются от щита этажа
        private void ConnectCommon(StoreyParts storey, HousePart common, BoardColumn column, int number) {
            RoomWiring wiring = new(common.Plan, new WallSpace(common.Plan));
            BoardPlace board = column.Boards[number];
            WirePoint source = wiring.AddPoint(WirePointType.FloorBoard, board.Position, RoomWiring.GetMiddle(WallItemType.FloorBoard), board.IsSeen, Circuits.Main);
            wiring.AddPoint(WirePointType.Riser, column.Riser, number < _storeys.Count - 1 ? WiringPlan.RunHeight : 0f, false, Circuits.Main);
            foreach (WallItemPlan lift in common.Plan.WallItems.Where(i => i.Type == WallItemType.LiftDoors)) {
                WallItemShape doors = WallItemShapes.Get(lift.Type);
                wiring.AddPoint(WirePointType.Fixed, lift.Position + Vector2Int.right * (doors.Width / 2), doors.Height, true, Circuits.Main);
            }

            wiring.PlanPoints();
            wiring.Connect(source, new WallRouter(common.IsOpen, wiring.Wiring.Wires, source.Position, _ => 1f));
            storey.Plan.Wiring.Flats[0].Merge(wiring.Wiring);
        }

        private static WiringPlan PlanFlat(StoreyParts storey, HousePart flat, Vector2Int board, HashSet<Vector2Int> taken) {
            WallSpace space = new(flat.Plan);
            RoomWiring wiring = new(flat.Plan, space, flat.Flat, reserved: taken) { UnderFloor = BasementNetworksPlanner.HasMains(storey.Plan) ? new Dictionary<Vector2Int, WireSides>() : storey.Plan.Wiring.Under };
            Vector2Int? place = BoardPlaces.FindPanel(flat.Plan, space, flat.Entrance, true);
            if (place is { } position) {
                flat.Plan.WallItems.Add(new WallItemPlan { Type = WallItemType.ElectricPanel, Position = position });
            }

            Vector2 door = flat.Entrance.Area.center;
            Vector2Int panel = place ?? flat.Plan.Walls.Where(w => !taken.Contains(w)).OrderBy(w => (w + Vector2.one / 2f - door).sqrMagnitude).ThenBy(w => w.x).ThenBy(w => w.y).First();
            WirePoint source = wiring.AddPoint(WirePointType.Panel, panel, RoomWiring.GetMiddle(WallItemType.ElectricPanel), place != null, Circuits.Street);
            wiring.PlanPoints();
            HousePart common = storey.Commons[flat.Section];
            wiring.Connect(source, new WallRouter(c => flat.IsOpen(c) || common.IsOpen(c), wiring.Wiring.Wires, panel, c => flat.IsOpen(c) ? 1f : CommonWallCost), board);
            taken.UnionWith(wiring.Wiring.Points.Where(p => p.Type != WirePointType.Lamp).Select(p => p.Position));
            flat.ReturnItems(storey.Plan);
            return wiring.Wiring;
        }

        private void LayUnderFloor(BoardPlace main, List<BoardColumn> columns) {
            Dictionary<Vector2Int, WireSides> under = _house.Wiring.Under;
            BuildingPowerPlanner.LayInlet(_house, under, NetworkKind.LowVoltage, main.Position);
            // У одного края щита кабель приходит, от другого расходится
            Vector2Int outgoing = main.Position + Vector2Int.right * (_house.IsEndOn ? 0 : main.Width - 1);
            Vector2Int first = columns[0].Riser;
            if (outgoing != main.Position) {
                under.Connect(main.Position, outgoing);
            }

            UnderFloor.LayComb(under, _house.IsEndOn, _house.IsEndOn ? first.x : first.y, columns.Select(c => c.Riser).Append(outgoing).ToList());
        }
    }
}
