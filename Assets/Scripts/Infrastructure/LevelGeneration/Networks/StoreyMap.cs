using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Быстрые ответы, что в клетке этажа: трубы спрашивают это тысячи раз
    public class StoreyMap {
        public static readonly Vector2Int[] Steps = { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left };

        private const int PassageCost = 5, ForeignCost = 12, SharedCost = 3;

        public readonly HousePlan Plan;

        private readonly RoomPlan[,] _rooms;
        private readonly CellMarks[,] _marks;

        public StoreyMap(HousePlan plan) {
            Plan = plan;
            _rooms = new RoomPlan[plan.Size.x, plan.Size.y];
            _marks = new CellMarks[plan.Size.x, plan.Size.y];
            foreach (RoomPlan room in plan.Rooms) {
                foreach (Vector2Int cell in room.Cells) {
                    _rooms[cell.x, cell.y] = room;
                }
            }

            Mark(plan.Walls, CellMarks.Wall);
            foreach (PassagePlan passage in plan.Passages) {
                Mark(passage.Area.GetCells(), CellMarks.Passage);
            }

            foreach (WindowPlan window in plan.Windows) {
                Mark(new RectInt(window.Position, new Vector2Int(WindowPlan.Width, 1)).GetCells(), CellMarks.Window);
            }

            foreach (RectInt window in plan.SideWindows) {
                Mark(window.GetCells(), CellMarks.Window);
            }
        }

        private void Mark(IEnumerable<Vector2Int> cells, CellMarks mark) {
            foreach (Vector2Int cell in cells) {
                _marks[cell.x, cell.y] |= mark;
            }
        }

        public bool IsWall(Vector2Int cell) => Has(cell, CellMarks.Wall);

        public bool IsPassage(Vector2Int cell) => Has(cell, CellMarks.Passage);

        public bool IsUnderWindow(Vector2Int cell) => Has(cell, CellMarks.Window);

        public RoomPlan GetRoom(Vector2Int cell) => IsOnPlan(cell) ? _rooms[cell.x, cell.y] : null;

        private bool Has(Vector2Int cell, CellMarks mark) => IsOnPlan(cell) && (_marks[cell.x, cell.y] & mark) != 0;

        private bool IsOnPlan(Vector2Int cell) => cell.x >= 0 && cell.y >= 0 && cell.x < Plan.Size.x && cell.y < Plan.Size.y;

        // Стены вокруг комнаты, без углов
        public IEnumerable<Vector2Int> GetWalls(RoomPlan room) => room.Cells.SelectMany(c => Steps.Select(s => c + s)).Where(IsWall).Distinct();

        public bool IsBeside(Vector2Int wall, RoomPlan room) {
            foreach (Vector2Int step in Steps) {
                if (GetRoom(wall + step) == room) {
                    return true;
                }
            }

            return false;
        }

        // По другую сторону стены соседняя квартира
        public bool IsShared(Vector2Int wall, int flat) {
            foreach (Vector2Int step in Steps) {
                if (GetRoom(wall + step) is { Flat: > 0 } room && room.Flat != flat) {
                    return true;
                }
            }

            return false;
        }

        // Стена чужой жилой комнаты, если с другой стороны не своя квартира и не общее место
        public bool IsForeign(Vector2Int wall, int flat) {
            bool isForeign = false;
            foreach (Vector2Int step in Steps) {
                if (GetRoom(wall + step) is { } room) {
                    if (room.Flat == flat || room.Flat == 0) {
                        return false;
                    }

                    isForeign |= room.Type is RoomType.LivingRoom or RoomType.Bedroom or RoomType.Study;
                }
            }

            return isForeign;
        }

        // Цена клетки для трубы квартиры: порог, чужие комнаты и по возможности общие с соседями стены она обходит
        public int GetCost(Vector2Int cell, int flat) => 1 + (IsPassage(cell) ? PassageCost : 0) + (IsForeign(cell, flat) ? ForeignCost : IsShared(cell, flat) ? SharedCost : 0);

        [Flags]
        private enum CellMarks : byte {
            Wall = 1,
            Passage = 2,
            Window = 4
        }
    }
}
