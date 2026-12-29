using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Связь в школе и детском саду: шкафчик в кабинете, стояк, на этаже коробка в коридоре, от неё кабели в кабинеты
    public class SchoolTelecomPlanner {
        // Где нужен интернет
        private static readonly RoomType[] Offices = { RoomType.Study, RoomType.StaffRoom, RoomType.Library, RoomType.MedicalRoom };
        private static readonly RoomType[] Corridors = { RoomType.Corridor, RoomType.Vestibule };

        // В коридоре шкафчик вешают, только если в кабинетах нет места
        private const float CorridorCost = 40f;

        private readonly HousePlan _house;
        private readonly List<TelecomStorey> _storeys;
        private readonly FurniturePlan _rack;

        public SchoolTelecomPlanner(HousePlan house) {
            _house = house;
            _storeys = house.AllStoreys.Select(s => new TelecomStorey(s)).ToList();
            _rack = BuildingTelecomPlanner.GetRack(house);
        }

        public void PlanAll() {
            HouseNetwork inlet = _rack == null ? _storeys[0].AddPart(TelecomPart.Inlet) : null;
            List<List<BoardPlace>> places = _storeys.Select((s, i) => i == 0 ? FindPlaces(s, WallItemType.TelecomBox, Offices, 0f).Concat(FindPlaces(s, WallItemType.TelecomBox, Corridors, CorridorCost)).ToList() : FindPlaces(s, WallItemType.FloorTelecomBox, Corridors.Concat(Offices).ToArray(), 0f)).ToList();
            BoardColumn column = BoardColumn.Pick(_storeys.Select(s => s.Plan).ToList(), _house.Walls, places, w => _storeys.Any(s => s.Taken.Contains(w)), _ => 0f);
            for (int i = 0; i < _storeys.Count; i++) {
                TelecomStorey storey = _storeys[i];
                HouseNode box = storey.HangBox(i == 0 ? WallItemType.TelecomBox : WallItemType.FloorTelecomBox, column.Boards[i]);
                bool IsOpen(Vector2Int cell) => storey.Plan.Walls.Contains(cell) || storey.Plan.IsPassage(cell);
                HouseNetwork trunk = storey.AddPart(TelecomPart.Trunk);
                BuildingTelecomPlanner.AddRiser(storey, trunk, box, column.Riser, i < _storeys.Count - 1, IsOpen);
                List<HouseNode> outlets = storey.Plan.Rooms.Where(r => Offices.Contains(r.Type)).Select(r => TelecomOutlets.Place(storey.Plan, r, null, 0, storey.Taken)).ToList();
                if (outlets.Count > 0) {
                    storey.Lay(TelecomPart.Rooms, TelecomStorey.OwnFlat, box, outlets, IsOpen, _ => 1f, trunk);
                }

                if (i == 0 && inlet != null) {
                    LayUnderFloor(inlet, box.Position);
                }
            }

            if (_rack != null) {
                BuildingTelecomPlanner.AddRackInlet(_house, _rack);
            }

            _storeys.ForEach(s => s.Finish());
        }

        private void LayUnderFloor(HouseNetwork network, Vector2Int box) {
            HouseInlet inlet = Inlets.Add(_house, NetworkKind.Telecom, Side.South, box.x);
            network.Nodes.Add(new HouseNode { Type = HouseNodeType.Inlet, Position = inlet.Position });
            UnderFloor.LayComb(network.Under, false, box.y, new[] { inlet.Position, box });
        }

        private static List<BoardPlace> FindPlaces(TelecomStorey storey, WallItemType type, RoomType[] rooms, float cost) {
            WallSpace space = new(storey.Plan);
            return storey.Plan.Rooms.Where(r => rooms.Contains(r.Type)).SelectMany(r => BoardPlaces.Find(storey.Plan, space, r, type)).Where(p => !storey.Taken.Contains(p.Position))
                .Select(p => new BoardPlace(p.Position, p.Width, p.IsSeen, p.Cost + cost)).ToList();
        }
    }
}
