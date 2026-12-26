using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // План дома в клетках: из него потом ставятся стены, полы, двери и мебель. Одна клетка — полметра
    public class HousePlan {
        public readonly List<RoomPlan> Rooms = new();
        public readonly List<PassagePlan> Passages = new();
        public readonly List<FurniturePlan> Furniture = new();
        public readonly List<WindowPlan> Windows = new();
        public readonly List<WallItemPlan> WallItems = new();
        public readonly HashSet<Vector2Int> Walls = new();
        public Vector2Int Size;

        public RoomPlan GetRoom(Vector2Int cell) => Rooms.Find(r => r.Cells.Contains(cell));

        public bool IsInside(Vector2Int cell) => Walls.Contains(cell) || IsFloor(cell);

        public bool IsFloor(Vector2Int cell) => Rooms.Any(r => r.Cells.Contains(cell)) || IsPassage(cell);

        public bool IsPassage(Vector2Int cell) => Passages.Any(p => p.Area.Contains(cell));
    }

    public class RoomPlan {
        public RoomType Type;
        public HashSet<Vector2Int> Cells;
        public RectInt Bounds;

        public RoomPlan(RoomType type, IReadOnlyCollection<RectInt> parts) {
            Type = type;
            Cells = parts.SelectMany(p => p.GetCells()).ToHashSet();
            Bounds = new RectInt {
                min = new Vector2Int(parts.Min(p => p.xMin), parts.Min(p => p.yMin)),
                max = new Vector2Int(parts.Max(p => p.xMax), parts.Max(p => p.yMax))
            };
        }
    }

    // Проём в стене: с дверью или просто арка
    public class PassagePlan {
        public RectInt Area;
        public bool HasDoor;
        public bool IsEntrance;

        // Двери нарисованы только анфас, поэтому стоят только в горизонтальных стенах
        public bool IsInHorizontalWall => Area.height == 1 && Area.width > 1;
    }

    public class FurniturePlan {
        public FurnitureType Type;
        public Vector2Int Position;
        public bool IsMirrored;
        public Side Wall;

        public RectInt Footprint => FurnitureShapes.Get(Type).GetFootprint(Position);
    }

    // Окно в наружной стене. Position — левая из клеток стены под ним
    public class WindowPlan {
        public const int Width = 3;

        public Vector2Int Position;
        public bool IsSeenFromOutside;
        public CurtainsType Curtains;
    }

    // Предмет на стене. Position — левая из клеток стены под ним
    public class WallItemPlan {
        public WallItemType Type;
        public Vector2Int Position;
    }

    public enum CurtainsType {
        None,
        Open,
        Closed
    }

    public enum RoomType {
        Hall,
        LivingRoom,
        Kitchen,
        Bedroom,
        Study,
        Bathroom,
        Pantry,
        Workshop
    }

    public enum Side {
        None,
        North,
        South,
        West,
        East
    }

    public static class RectIntExtensions {
        public static IEnumerable<Vector2Int> GetCells(this RectInt rect) {
            for (int x = rect.xMin; x < rect.xMax; x++) {
                for (int y = rect.yMin; y < rect.yMax; y++) {
                    yield return new Vector2Int(x, y);
                }
            }
        }
    }
}
