using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Стояк и щиты этажей около него: стояк на всех этажах в одной клетке, щиты там, где на стене есть место
    public class BoardColumn {
        public readonly Vector2Int Riser;

        // Снизу вверх. IsSeen — висит на видимой стене
        public readonly List<BoardPlace> Boards = new();

        private BoardColumn(Vector2Int riser) {
            Riser = riser;
        }

        // places — куда на каждом этаже можно повесить щит. isTaken — где стояку не место
        public static BoardColumn Pick(IReadOnlyList<HousePlan> storeys, IEnumerable<Vector2Int> walls, IReadOnlyList<List<BoardPlace>> places, Func<Vector2Int, bool> isTaken, Func<Vector2Int, float> getCost) {
            const float noPlace = 1000f, sideWall = 3f, window = 100f, lamp = 4f;
            Vector2Int riser = walls.Where(w => !isTaken(w) && storeys.All(s => s.Walls.Contains(w)))
                .OrderBy(w => getCost(w) + (Taps.IsInHorizontalWall(storeys[0], w) ? 0f : sideWall) + (storeys.Any(s => s.IsUnderWindow(w)) ? window : 0f) + (storeys.Any(s => IsBehindLamp(s, w)) ? lamp : 0f) + places.Sum(p => p.Where(b => !b.IsOver(w)).Select(b => b.GetCost(w)).DefaultIfEmpty(noPlace).Min()) / places.Count)
                .ThenBy(w => w.x).ThenBy(w => w.y).First();
            BoardColumn column = new(riser);
            column.Boards.AddRange(places.Select(p => p.Where(b => !b.IsOver(riser)).OrderBy(b => b.GetCost(riser)).ThenBy(b => b.Position.x).ThenBy(b => b.Position.y).First()));
            return column;
        }

        // Лампа рисуется под потолком и на экране ложится на стояк в стене за ней или перед ней
        private static bool IsBehindLamp(HousePlan storey, Vector2Int wall) => storey.CeilingLamps.Any(l => l.x == wall.x && Mathf.Abs(l.y - wall.y) <= WiringPlan.RunHeight);
    }

    public readonly struct BoardPlace {
        public readonly Vector2Int Position;
        public readonly int Width;
        public readonly bool IsSeen;

        // Насколько это место хуже лучшего, в клетках: столько не жалко отойти
        public readonly float Cost;

        public BoardPlace(Vector2Int position, int width, bool isSeen, float cost) {
            Position = position;
            Width = width;
            IsSeen = isSeen;
            Cost = cost;
        }

        public bool IsOver(Vector2Int cell) => cell.y == Position.y && cell.x >= Position.x && cell.x < Position.x + Width;

        // До ближнего края
        private float GetDistance(Vector2Int cell) => (cell - new Vector2Int(Mathf.Clamp(cell.x, Position.x, Position.x + Width - 1), Position.y)).magnitude;

        public float GetCost(Vector2Int riser) => GetDistance(riser) + Cost;
    }
}
