using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Вода в школе, детском саду, магазине и тепловом пункте: у каждой группы комнат с раковинами друг над другом свой стояк,
    // у каждой комнаты свои краны
    public class PublicWaterPlanner {
        // Приборов в магазине нет, но вода туда заведена: вводной кран в служебной комнате
        private static readonly RoomType[] ServiceRooms = { RoomType.HeatPoint, RoomType.StaffRoom, RoomType.Storeroom };

        private readonly HousePlan _house;
        private readonly List<HousePlan> _storeys;

        public PublicWaterPlanner(HousePlan house) {
            _house = house;
            _storeys = house.AllStoreys.ToList();
        }

        public void PlanAll() {
            List<WaterUser>[] users = _storeys.Select(s => HousePart.Cut(s, s.Rooms.Select(r => new[] { r })).Select(p => new WaterUser(s, p)).Where(u => u.Taps.Count > 0).ToList()).ToArray();
            List<HashSet<Vector2Int>> taken = users.Select(WaterUser.SpreadTaps).ToList();
            List<WaterColumn> columns = new();
            for (int storey = _storeys.Count - 1; storey >= 0; storey--) {
                while (users[storey].Count > 0) {
                    WaterUser top = users[storey][0];
                    List<WaterUser> below = users.Select(u => u.Find(o => o.MainCells.Overlaps(top.MainCells))).ToList();
                    for (int i = 0; i < below.Count; i++) {
                        users[i].Remove(below[i]);
                    }

                    WaterColumn column = new(_storeys, below);
                    column.PlaceRiser(taken);
                    column.ConnectAll(taken);
                    columns.Add(column);
                }
            }

            if (columns.Count > 0) {
                UnderFloorWater.Lay(_house, columns);
            } else {
                PlaceMeter();
            }
        }

        private void PlaceMeter() {
            RoomPlan room = _house.Rooms.Where(r => ServiceRooms.Contains(r.Type)).OrderBy(r => System.Array.IndexOf(ServiceRooms, r.Type)).First();
            HashSet<Vector2Int> taken = _house.Wiring.Points.Select(p => p.Position).ToHashSet();
            foreach (WallItemPlan item in _house.WallItems) {
                taken.UnionWith(Enumerable.Range(0, WallItemShapes.Get(item.Type).Width).Select(i => item.Position + Vector2Int.right * i));
            }

            Vector2Int place = _house.Walls.Where(w => room.Cells.Contains(w + Vector2Int.down) && !taken.Contains(w)).OrderBy(w => w.x).ThenBy(w => w.y).First();
            _house.Plumbing = new PlumbingPlan();
            _house.Plumbing.Points.Add(new PipePoint { Type = PipePointType.Meter, Position = place });
            _house.Plumbing.Cold[place] = WireSides.None;
            HouseInlet inlet = Inlets.Add(_house, NetworkKind.ColdWater, Side.South, place.x);
            _house.Plumbing.Points.Add(new PipePoint { Type = PipePointType.Inlet, Position = inlet.Position });
            UnderFloor.LayComb(_house.Plumbing.ColdUnder, false, place.y, new[] { inlet.Position, place });
        }
    }
}
