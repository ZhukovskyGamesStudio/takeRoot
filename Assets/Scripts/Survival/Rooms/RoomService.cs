using System.Collections.Generic;
using System.Linq;
using LevelGeneration;
using UnityEngine;

namespace Survival {
    public class RoomService : IRoomService {
        private static readonly Vector2Int[] Sides = { Vector2Int.down, Vector2Int.up, Vector2Int.left, Vector2Int.right };

        private readonly List<Room> _rooms = new();
        private readonly Dictionary<Vector2Int, Room> _cells = new();

        public Room Outdoors { get; } = new();
        public IReadOnlyList<Room> Rooms => _rooms;

        // plan == null на нарисованной карте: домов с планами там нет, и всё считается улицей
        public RoomService(DistrictPlan plan) {
            if (plan == null) {
                return;
            }

            foreach (PlacedHouse house in plan.Houses) {
                int storey = 0;
                foreach (HousePlan part in house.Plan.AllStoreys) {
                    AddStorey(house, part, storey++);
                }

                if (house.Plan.Basement != null) {
                    AddStorey(house, house.Plan.Basement, Storeys.Basement);
                }
            }
        }

        public Room Get(Vector2Int cell) => _cells.GetValueOrDefault(cell) ?? Outdoors;

        private void AddStorey(PlacedHouse house, HousePlan plan, int storey) {
            Vector2Int shift = house.Position + Vector2Int.up * (storey * Storeys.MapOffset);
            foreach (RoomPlan roomPlan in plan.Rooms) {
                Room room = new() { Id = _rooms.Count + 1, Plan = roomPlan, House = house, Storey = storey };
                foreach (Vector2Int cell in roomPlan.Cells) {
                    room.Cells.Add(cell + shift);
                    _cells[cell + shift] = room;
                }

                _rooms.Add(room);
            }

            // Стоящий в проёме или у самой стены греется там же, где соседняя комната
            List<(Vector2Int cell, Room room)> edges = new();
            foreach (Vector2Int cell in plan.Passages.SelectMany(p => p.Area.GetCells()).Concat(plan.Walls)) {
                foreach (Vector2Int side in Sides) {
                    if (_cells.TryGetValue(cell + side + shift, out Room near)) {
                        edges.Add((cell + shift, near));
                        break;
                    }
                }
            }

            // После всех, чтобы стены не принимали друг друга за комнаты
            foreach ((Vector2Int cell, Room room) in edges) {
                _cells.TryAdd(cell, room);
            }
        }
    }
}
