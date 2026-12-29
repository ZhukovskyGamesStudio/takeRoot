using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Ток в здании с одним хозяином: школа, детский сад, магазин, тепловой пункт, гаражи. Вводный щит в служебной комнате,
    // а если этажей несколько, то стояк и щит на каждом
    public class PublicPowerPlanner {
        // Где щиту место: чем раньше в списке, тем лучше
        private static readonly RoomType[] MainRooms = { RoomType.StaffRoom, RoomType.Storeroom, RoomType.HeatPoint, RoomType.Garage, RoomType.Laundry, RoomType.Corridor, RoomType.Vestibule, RoomType.Study };
        private static readonly RoomType[] FloorRooms = { RoomType.Corridor, RoomType.Vestibule, RoomType.StaffRoom, RoomType.Storeroom, RoomType.Study, RoomType.Laundry, RoomType.Library };

        // Столько клеток не жалко пройти до комнаты получше
        private const float WorseRoomCost = 3f;

        private readonly HousePlan _house;
        private readonly List<HousePlan> _storeys;

        public PublicPowerPlanner(HousePlan house) {
            _house = house;
            _storeys = house.AllStoreys.ToList();
        }

        public void PlanAll() {
            // На ряд гаражей одна линия, и ей хватает обычного щитка
            bool isSmall = _house.Scheme == HouseScheme.Garages;
            WallItemType type = isSmall ? WallItemType.ElectricPanel : WallItemType.MainBoard;
            BoardPlace main = FindPlaces(_house, type, MainRooms).OrderBy(p => p.Cost).ThenBy(p => p.Position.x).ThenBy(p => p.Position.y).First();
            Hang(_house, type, main);
            List<RoomWiring> wirings = _storeys.Select(s => new RoomWiring(s, new WallSpace(s))).ToList();
            for (int i = 0; i < _storeys.Count; i++) {
                _storeys[i].Wiring = wirings[i].Wiring;
            }

            WirePoint board = wirings[0].AddPoint(isSmall ? WirePointType.Panel : WirePointType.MainBoard, main.Position, RoomWiring.GetMiddle(type), main.IsSeen, Circuits.Street);
            if (_storeys.Count == 1) {
                Connect(_house, wirings[0], board);
            } else {
                ConnectStoreys(wirings, main);
            }

            BuildingPowerPlanner.LayInlet(_house, _house.Wiring.Under, NetworkKind.LowVoltage, main.Position);
        }

        private void ConnectStoreys(List<RoomWiring> wirings, BoardPlace main) {
            List<List<BoardPlace>> places = _storeys.Select(s => FindPlaces(s, WallItemType.FloorBoard, FloorRooms).Where(p => s != _house || !p.IsOver(main.Position) && !main.IsOver(p.Position)).ToList()).ToList();
            BoardColumn column = BoardColumn.Pick(_storeys, _house.Walls, places, main.IsOver, w => (w - main.Position).magnitude);
            for (int i = 0; i < _storeys.Count; i++) {
                BoardPlace place = column.Boards[i];
                Hang(_storeys[i], WallItemType.FloorBoard, place);
                WirePoint board = wirings[i].AddPoint(WirePointType.FloorBoard, place.Position, RoomWiring.GetMiddle(WallItemType.FloorBoard), place.IsSeen, Circuits.Main);
                wirings[i].AddPoint(WirePointType.Riser, column.Riser, i < _storeys.Count - 1 ? WiringPlan.RunHeight : 0f, false, Circuits.Main);
                Connect(_storeys[i], wirings[i], board);
            }

            UnderFloor.LayComb(_house.Wiring.Under, false, column.Riser.y, new[] { main.Position, column.Riser });
        }

        private static void Connect(HousePlan storey, RoomWiring wiring, WirePoint board) {
            wiring.PlanPoints();
            wiring.Connect(board, new WallRouter(storey, wiring.Wiring.Wires, board.Position, _ => 1f));
        }

        private static List<BoardPlace> FindPlaces(HousePlan storey, WallItemType type, RoomType[] rooms) {
            WallSpace space = new(storey);
            return storey.Rooms.Where(r => rooms.Contains(r.Type)).SelectMany(r => BoardPlaces.Find(storey, space, r, type).Select(p => new BoardPlace(p.Position, p.Width, p.IsSeen, p.Cost + Array.IndexOf(rooms, r.Type) * WorseRoomCost))).ToList();
        }

        private static void Hang(HousePlan storey, WallItemType type, BoardPlace place) {
            if (place.IsSeen) {
                storey.WallItems.Add(new WallItemPlan { Type = type, Position = place.Position });
            }
        }
    }
}
