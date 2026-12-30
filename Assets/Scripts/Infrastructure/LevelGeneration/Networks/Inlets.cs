using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Где сети входят в дом: клетка наружной стены, не вплотную к двери, тамбуру и чужому вводу
    public static class Inlets {
        private const float CellsPerMeter = 2f;

        // near — напротив чего, в клетках вдоль стены. max — дальше этого только если иначе некуда. getPenalty — чем внутри мешает это место, меньше — лучше
        public static HouseInlet Add(HousePlan house, NetworkKind kind, Side side, int near, int max = int.MaxValue, System.Func<Vector2Int, float> getPenalty = null) {
            List<Vector2Int> places = GetOuterWalls(house, side);
            List<Vector2Int> free = places.Where(p => house.Inlets.All(i => (i.Position - p).magnitude >= GetGap(kind, i.Kind))).ToList();
            HouseInlet inlet = new() { Kind = kind, Side = side, Position = (free.Count > 0 ? free : places).OrderBy(p => getPenalty?.Invoke(p) ?? 0f).ThenBy(p => GetAlong(p, side) > max).ThenBy(p => Mathf.Abs(GetAlong(p, side) - near)).ThenBy(p => GetAlong(p, side)).First() };
            house.Inlets.Add(inlet);
            return inlet;
        }

        // Ввод стоит у стены с подъездами, у остальных домов — у передней
        public static Side GetSide(HousePlan house) => house.IsApartments ? house.Entrances : Side.South;

        private static float GetGap(NetworkKind kind, NetworkKind other) => Mathf.Max(2f, NetworkKinds.GetGap(kind, other) * CellsPerMeter);

        // Крайние с этой стороны клетки дома, если там стена. Углы не годятся
        private static List<Vector2Int> GetOuterWalls(HousePlan house, Side side) {
            Dictionary<int, Vector2Int> outer = new();
            foreach (Vector2Int cell in house.Walls.Concat(house.Passages.SelectMany(p => p.Area.GetCells()))) {
                int along = GetAlong(cell, side);
                if (!outer.TryGetValue(along, out Vector2Int known) || IsFarther(cell, known, side)) {
                    outer[along] = cell;
                }
            }

            int min = outer.Keys.Min(), last = outer.Keys.Max();
            List<Vector2Int> walls = outer.Where(p => p.Key > min && p.Key < last && house.Walls.Contains(p.Value)).Select(p => p.Value).ToList();
            List<Vector2Int> open = walls.Where(w => !IsInAnnex(house, w, side) && IsOpen(house, w, side)).ToList();
            return open.Count > 0 ? open : walls;
        }

        // Стена тамбура или другой пристройки
        private static bool IsInAnnex(HousePlan house, Vector2Int wall, Side side) {
            if (!house.IsApartments && !house.IsPrivate) {
                return false;
            }

            RectInt main = house.GetBlocks()[0];
            return side switch { Side.North => wall.y != main.yMax - 1, Side.West => wall.x != main.xMin, Side.East => wall.x != main.xMax - 1, _ => wall.y != main.yMin };
        }

        // Рядом нет двери, а снаружи — пристройки
        private static bool IsOpen(HousePlan house, Vector2Int wall, Side side) {
            Vector2Int outside = side switch { Side.North => Vector2Int.up, Side.West => Vector2Int.left, Side.East => Vector2Int.right, _ => Vector2Int.down };
            Vector2Int along = new(Mathf.Abs(outside.y), Mathf.Abs(outside.x));
            return Enumerable.Range(-1, 3).Select(i => wall + along * i).All(c => house.Walls.Contains(c) && !house.IsInside(c + outside) && !house.IsInside(c + outside * 2));
        }

        private static bool IsFarther(Vector2Int cell, Vector2Int than, Side side) => side switch {
            Side.North => cell.y > than.y,
            Side.West => cell.x < than.x,
            Side.East => cell.x > than.x,
            _ => cell.y < than.y
        };

        private static int GetAlong(Vector2Int cell, Side side) => side is Side.West or Side.East ? cell.y : cell.x;
    }
}
