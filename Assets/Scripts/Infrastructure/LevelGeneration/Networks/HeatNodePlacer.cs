using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Узел ввода тепла: в подъезде или в служебной комнате. Если висеть ему негде, он есть только в линзе
    public class HeatNodePlacer {
        private static readonly RoomType[] InApartments = { RoomType.Stairwell }, InPublic = { RoomType.Laundry, RoomType.Stairwell, RoomType.Corridor, RoomType.Vestibule }, InShop = { RoomType.Storeroom, RoomType.StaffRoom };

        private readonly HouseNetworkBuilder _network;
        private readonly HouseAxes _axes;
        private readonly int _nearMain, _farMain;

        private HousePlan House => _network.House;

        // nearMain и farMain — где лежат обе магистрали поперёк дома
        public HeatNodePlacer(HouseNetworkBuilder network, HouseAxes axes, int nearMain, int farMain) {
            _network = network;
            _axes = axes;
            _nearMain = nearMain;
            _farMain = farMain;
        }

        // Ставит ввод и узел, возвращает клетку узла
        public Vector2Int? Place() {
            RoomType[] types = House.IsApartments ? InApartments : House.IsPublic ? InPublic : InShop;
            List<RoomPlan> rooms = House.Rooms.Where(r => types.Contains(r.Type) && !r.IsInShop).OrderBy(r => System.Array.IndexOf(types, r.Type)).ThenBy(GetToMiddle).ToList();
            return TryHang(rooms) ?? Hide(rooms);
        }

        private float GetToMiddle(RoomPlan room) => Mathf.Abs(_axes.GetAlong(Vector2Int.FloorToInt(room.Bounds.center)) - (_axes.AlongMin + _axes.AlongMax) / 2f);

        private Vector2Int? TryHang(List<RoomPlan> rooms) {
            WallSpace space = new(House);
            foreach (RoomPlan room in rooms) {
                foreach (Vector2Int wall in space.GetVisibleWalls(room).Where(w => space.IsFree(room, WallItemType.HeatNode, w, 0)).OrderBy(w => w.x)) {
                    Vector2Int middle = wall + Vector2Int.right * (WallItemShapes.Get(WallItemType.HeatNode).Width / 2);
                    // Дальняя стена наружная: труба с улицы выходит сразу рядом с узлом
                    Side side = middle.y == _network.Bounds.yMax - 1 ? Side.North : House.Entrances;
                    int toNode = side == Side.North ? 2 : 0;
                    if (InletPlacer.Find(House, _network.Bounds, side, c => Mathf.Abs(Mathf.Abs(GetAlongWall(c, side) - GetAlongWall(middle, side)) - toNode)) is { } inlet) {
                        WallItemPlan item = new() { Type = WallItemType.HeatNode, Position = wall };
                        House.WallItems.Add(item);
                        _network.AddInlet(inlet, side);
                        _network.AddItem(0, HouseNodeType.HeatNode, item);
                        Vector2Int turn = side is Side.West or Side.East ? new Vector2Int(middle.x, inlet.y) : new Vector2Int(inlet.x, middle.y);
                        Connect(inlet, turn);
                        Connect(turn, middle);
                        return middle;
                    }
                }
            }

            return null;
        }

        private static int GetAlongWall(Vector2Int cell, Side side) => side is Side.West or Side.East ? cell.y : cell.x;

        // Прямо напротив ввода, на ближней магистрали, лучше в боковой стене такой комнаты
        private Vector2Int? Hide(List<RoomPlan> rooms) {
            Side[] sides = House.IsApartments ? new[] { House.Entrances } : new[] { Side.North, Side.South };
            foreach (Side side in sides) {
                int main = side is Side.North or Side.East ? _farMain : _nearMain;
                Vector2Int GetNode(Vector2Int inlet) => _axes.At(_axes.GetAlong(inlet), main);
                float GetScore(Vector2Int inlet) {
                    int index = rooms.FindIndex(r => IsSideWall(r, GetNode(inlet)));
                    return index < 0 ? rooms.Count + 1 : index;
                }

                List<Vector2Int> places = InletPlacer.GetPlaces(House, _network.Bounds, side).Where(c => House.Walls.Contains(GetNode(c))).OrderBy(GetScore).ThenBy(c => c.x).ThenBy(c => c.y).ToList();
                if (places.Count > 0) {
                    _network.AddInlet(places[0], side);
                    _network.AddNode(0, HouseNodeType.HeatNode, GetNode(places[0]), 0, 1.5f);
                    Connect(places[0], GetNode(places[0]));
                    return GetNode(places[0]);
                }
            }

            return null;
        }

        private bool IsSideWall(RoomPlan room, Vector2Int cell) => _network.Storeys[0].IsBeside(cell, room);

        private void Connect(Vector2Int from, Vector2Int to) => HouseNetworkBuilder.LayStraight(_network.At(0).Under, from, to);
    }
}
