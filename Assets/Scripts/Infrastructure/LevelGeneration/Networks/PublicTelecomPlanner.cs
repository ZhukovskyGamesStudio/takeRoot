using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Связь там, где хозяин один. В частном доме и магазине кабель идёт сразу к розетке,
    // в школе и детском саду — к коробке в коридоре, а от неё к розеткам на этажах
    public class PublicTelecomPlanner {
        // Где в школе нужен интернет
        private static readonly RoomType[] OfficeRooms = { RoomType.Study, RoomType.StaffRoom, RoomType.Library, RoomType.MedicalRoom };
        private const int MaxOutlets = 3;

        private readonly HousePlan _house;
        private readonly List<HousePlan> _storeys;

        public PublicTelecomPlanner(HousePlan house) {
            _house = house;
            _storeys = house.AllStoreys.ToList();
        }

        public void PlanAll() {
            if (_house.IsPublic) {
                PlanWithBox();
            } else {
                PlanSingle();
            }
        }

        private void PlanSingle() {
            HashSet<Vector2Int> taken = TelecomOutlets.GetTaken(_house);
            Side side = _house.IsPrivate ? BuildingPowerPlanner.GetStreetSide(_house) : Side.South;
            HouseNode outlet = TelecomOutlets.Find(_house, 0, taken);
            HouseInlet inlet = Inlets.Add(_house, NetworkKind.Telecom, side, outlet.Position.x);
            HouseNetwork network = TelecomOutlets.AddNetwork(_house);
            network.Nodes.Add(new HouseNode { Type = HouseNodeType.Inlet, Position = inlet.Position });
            network.Nodes.Add(outlet);
            new WallRouter(_house, network.Lines, inlet.Position, _ => 1f).Lay(outlet.Position);
        }

        private void PlanWithBox() {
            List<HouseNetwork> networks = _storeys.Select(TelecomOutlets.AddNetwork).ToList();
            List<HashSet<Vector2Int>> taken = _storeys.Select(TelecomOutlets.GetTaken).ToList();
            List<RoomPlan> corridors = _house.Rooms.Where(r => r.Type is RoomType.Corridor or RoomType.Vestibule).ToList();
            Vector2Int board = _house.Wiring.Points.Find(p => p.Type == WirePointType.FloorBoard).Position;
            List<BoardPlace> places = corridors.SelectMany(r => BoardPlaces.Find(_house, new WallSpace(_house), r, WallItemType.TelecomBox)).Where(p => !taken[0].Contains(p.Position)).ToList();
            BoardColumn column = BoardColumn.Pick(_storeys, _house.Walls, new[] { places }, w => taken.Any(t => t.Contains(w)), w => (w - board).magnitude);
            BoardPlace box = column.Boards[0];
            WallItemPlan item = null;
            if (box.IsSeen) {
                item = new WallItemPlan { Type = WallItemType.TelecomBox, Position = box.Position };
                _house.WallItems.Add(item);
            }

            networks[0].Nodes.Add(new HouseNode { Type = HouseNodeType.TelecomBox, Position = box.Position, Height = RoomWiring.GetMiddle(WallItemType.TelecomBox), Item = item });
            new WallRouter(_house, networks[0].Lines, box.Position, _ => 1f).Lay(column.Riser);

            List<(RoomPlan room, int storey)> offices = _storeys.SelectMany((s, i) => s.Rooms.Where(r => OfficeRooms.Contains(r.Type)).Select(r => (r, i))).OrderBy(o => System.Array.IndexOf(OfficeRooms, o.r.Type)).Take(MaxOutlets).ToList();
            for (int i = 0; i < _storeys.Count; i++) {
                networks[i].Nodes.Add(new HouseNode { Type = HouseNodeType.Riser, Position = column.Riser, Height = i < _storeys.Count - 1 ? WiringPlan.RunHeight : 0f });
                taken[i].Add(column.Riser);
                Dictionary<Vector2Int, WireSides> lines = new();
                WallRouter router = new(_storeys[i], lines, column.Riser, _ => 1f);
                foreach (RoomPlan room in offices.Where(o => o.storey == i).Select(o => o.room)) {
                    HouseNode outlet = TelecomOutlets.Place(_storeys[i], room, null, 0, taken[i]);
                    networks[i].Nodes.Add(outlet);
                    router.Lay(outlet.Position);
                }

                networks[i].Lines.Merge(lines);
            }

            HouseInlet inlet = Inlets.Add(_house, NetworkKind.Telecom, Side.South, box.Position.x);
            networks[0].Nodes.Add(new HouseNode { Type = HouseNodeType.Inlet, Position = inlet.Position });
            UnderFloor.LayComb(networks[0].Under, false, box.Position.y, new[] { inlet.Position, box.Position });
        }
    }
}
