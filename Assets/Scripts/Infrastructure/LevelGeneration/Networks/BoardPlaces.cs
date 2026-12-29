using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Где повесить щит или коробку: на видимой стене, свободной от окон, дверей, мебели и всего, что уже висит
    public static class BoardPlaces {
        // В узкой комнате низ щита прячется за ближней стеной. Это терпимо, если свободна и видна его верхняя часть:
        // место проверяется по предмету той же ширины, который висит повыше
        private static readonly Dictionary<WallItemType, WallItemType> UpperParts = new() {
            { WallItemType.MainBoard, WallItemType.KitchenCabinet },
            { WallItemType.FloorBoard, WallItemType.PictureLandscape },
            { WallItemType.ElectricPanel, WallItemType.TelecomBox }
        };

        // Лучше отойти на столько клеток, чем повесить щит там, где низа не видно. Совсем спрятанный — только если других мест нет
        private const float HiddenBottomCost = 2f, TightCost = 5f, BehindFurnitureCost = 6f, HiddenCost = 200f;

        // Щит, закрытый шкафом больше чем на столько, уже не виден
        private const float MaxBehindFurniture = 0.4f;

        // Щиток поближе к входу: в прихожей, а если там нет места, то в другой комнате. canHideBottom — годится ли место, где низ не виден
        public static Vector2Int? FindPanel(HousePlan plan, WallSpace space, PassagePlan entrance, bool canHideBottom) {
            const WallItemType type = WallItemType.ElectricPanel;
            Vector2 door = entrance.Area.center;
            IEnumerable<RoomPlan> rooms = plan.Rooms.Where(r => r.Type is not (RoomType.Bathroom or RoomType.Toilet))
                .OrderByDescending(r => r.Type == RoomType.Hall).ThenBy(r => r.Type == RoomType.Shop).ThenBy(r => (r.Bounds.center - door).sqrMagnitude);
            foreach (RoomPlan room in rooms) {
                List<Vector2Int> walls = space.GetVisibleWalls(room).ToList(), places = walls.Where(w => space.IsFree(room, type, w, 0)).ToList();
                if (places.Count == 0 && canHideBottom) {
                    places = walls.Where(w => space.IsFree(room, UpperParts[type], w, 0) && GetPartBehindFurniture(plan, room, type, w) <= MaxBehindFurniture).ToList();
                }

                if (places.Count > 0) {
                    return places.OrderBy(p => (p + Vector2.one / 2f - door).sqrMagnitude).ThenBy(p => p.x).First();
                }
            }

            return null;
        }

        // Все места в этих комнатах: где щит виден целиком, где низ прячется, и на боковых стенах, которых не видно
        public static IEnumerable<BoardPlace> Find(HousePlan plan, WallSpace space, RoomPlan room, WallItemType type) {
            int width = WallItemShapes.Get(type).Width;
            foreach (Vector2Int wall in space.GetVisibleWalls(room)) {
                if (space.IsFree(room, type, wall, 0)) {
                    yield return new BoardPlace(wall, width, true, 0f);
                } else {
                    // Между окнами школьного коридора щит помещается только впритык
                    WallItemType upper = UpperParts.GetValueOrDefault(type, type);
                    bool isTight = !space.IsFree(room, upper, wall, 0);
                    float behind = GetPartBehindFurniture(plan, room, type, wall);
                    if (behind <= MaxBehindFurniture && (!isTight || space.IsFree(room, upper, wall, 0, 0f))) {
                        yield return new BoardPlace(wall, width, true, HiddenBottomCost + (isTight ? TightCost : 0f) + behind * BehindFurnitureCost);
                    }
                }
            }

            foreach (Vector2Int wall in plan.Walls) {
                if (IsAccessible(plan, room, wall + Vector2Int.left) || IsAccessible(plan, room, wall + Vector2Int.right)) {
                    yield return new BoardPlace(wall, 1, false, HiddenCost);
                }
            }
        }

        private static float GetPartBehindFurniture(HousePlan plan, RoomPlan room, WallItemType type, Vector2Int wall) {
            Rect area = WallItemShapes.Get(type).GetArea(wall.x);
            return plan.Furniture.Where(f => room.Cells.Contains(f.Footprint.position) && f.Footprint.xMin < area.xMax && f.Footprint.xMax > area.xMin && f.Footprint.y < wall.y)
                .Select(f => Mathf.Clamp01((f.Position.y + FurnitureShapes.Get(f.Type).Height - wall.y - area.yMin) / area.height)).DefaultIfEmpty().Max();
        }

        // К щиту можно подойти
        private static bool IsAccessible(HousePlan plan, RoomPlan room, Vector2Int cell) {
            return room.Cells.Contains(cell) && !plan.AllStairs.Any(s => s.Area.Contains(cell)) && !plan.Furniture.Any(f => f.Footprint.Contains(cell));
        }
    }
}
