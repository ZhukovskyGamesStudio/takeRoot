using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Газ частного дома: ввод в наружной стене поближе к котлу, счётчик и котёл. Плита у них электрическая
    public class PrivateGasPlanner {
        private const float OtherRoom = 15f, UnderWindow = 6f, NearWater = 6f;

        // Между вводом и котлом помещается счётчик
        private const int ToBoiler = 2;

        private readonly HouseNetworkBuilder _network;

        public PrivateGasPlanner(HousePlan house) {
            _network = new HouseNetworkBuilder(house, NetworkKind.Gas);
        }

        public void Plan() {
            HousePlan house = _network.House;
            WallItemPlan boiler = house.WallItems.Find(i => i.Type == WallItemType.Boiler);
            if (boiler == null) {
                return;
            }

            StoreyMap map = _network.Storeys[0];
            RoomPlan room = map.GetRoom(boiler.Position + Vector2Int.down);
            List<Vector2Int> water = house.Plumbing?.Points.Where(p => p.Type == PipePointType.Meter).Select(p => p.Position).ToList() ?? new List<Vector2Int>();
            float GetScore(Vector2Int cell) {
                float score = Mathf.Abs(cell.x - boiler.Position.x) + Mathf.Abs(cell.y - boiler.Position.y) + Mathf.Max(0, ToBoiler - Mathf.Abs(cell.x - boiler.Position.x) - Mathf.Abs(cell.y - boiler.Position.y)) * 8f;
                score += map.IsBeside(cell, room) ? 0f : OtherRoom;
                return score + (map.IsUnderWindow(cell) ? UnderWindow : 0f) + (water.Any(w => (w - cell).sqrMagnitude <= 1) ? NearWater : 0f);
            }

            (Vector2Int position, Side side) = new[] { Side.South, Side.North, Side.West, Side.East }
                .SelectMany(s => InletPlacer.GetPlaces(house, _network.Bounds, s).Select(c => (c, s))).OrderBy(p => GetScore(p.c)).ThenBy(p => p.c.x).ThenBy(p => p.c.y).First();
            _network.AddInlet(position, side);
            _network.AddItem(0, HouseNodeType.Boiler, boiler);
            GasBranch.Lay(_network, 0, room, position, boiler.Position, c => map.GetCost(c, 0));
        }
    }
}
