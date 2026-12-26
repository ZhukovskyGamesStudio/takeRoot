using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Окна жилых комнат: по возможности посередине наружной стены, но не за шкафом. Боковых стен не видно, поэтому
    // окна бывают только в передней и задней
    public class WindowPlacer {
        // Низ окна: столешница и тумба под ним помещаются, шкаф уже нет
        private const float SillHeight = 1.75f;
        private const int CornerDistance = 1;

        // С такой шириной наружной стены одно окно смотрелось бы одиноко
        private const int TwoWindowsWidth = 10;

        private static readonly RoomType[] RoomsWithWindows = { RoomType.LivingRoom, RoomType.Kitchen, RoomType.Bedroom, RoomType.Study, RoomType.Landing, RoomType.Stairwell };

        private readonly HousePlan _plan;

        public WindowPlacer(HousePlan plan) {
            _plan = plan;
        }

        public void PlaceAll() {
            foreach (RoomPlan room in _plan.Rooms) {
                PlaceFront(room);
                PlaceBack(room);
            }
        }

        // Останется ли место для окна, если поставить ещё и эту мебель
        public bool IsPlaceLeft(RoomPlan room, IReadOnlyCollection<FurniturePlan> added) {
            return FindBackPlaces(room, new FurniturePlan[0]).Count == 0 || FindBackPlaces(room, added).Count > 0;
        }

        // В передней стене мебель стоит к окну спиной и изнутри его не закрывает
        private void PlaceFront(RoomPlan room) {
            // В подъезде на первом этаже вместо окна дверь
            if (room.Type == RoomType.Stairwell && _plan.Passages.Any(p => p.IsEntrance && room.Cells.Contains(p.Area.position + Vector2Int.up))) {
                return;
            }

            Place(FindPlaces(room, room.Bounds.yMin - 1, Vector2Int.down), room.Bounds.yMin - 1, true, room.Type == RoomType.Stairwell);
        }

        private void PlaceBack(RoomPlan room) {
            Place(FindBackPlaces(room, new FurniturePlan[0]), room.Bounds.yMax, false);
        }

        private void Place(List<int> places, int wallY, bool isSeenFromOutside, bool isStairwell = false) {
            if (places.Count == 0) {
                return;
            }

            float left = places.Min() - CornerDistance, width = places.Max() + WindowPlan.Width + CornerDistance - left;
            // Балконная дверь и окно рядом с ней — одно целое
            PassagePlan balcony = isSeenFromOutside ? _plan.Passages.Find(p => p.IsToBalcony && p.Area.y == wallY && places.Any(x => Mathf.Abs(x - p.Area.x) <= BalconyPlan.Width)) : null;
            if (balcony != null) {
                int nearest = places.OrderBy(x => Mathf.Abs(x + WindowPlan.Width * 0.5f - balcony.Area.center.x)).First();
                _plan.Windows.Add(new WindowPlan { Position = new Vector2Int(nearest, wallY), IsSeenFromOutside = true });
                return;
            }

            float[] centers = width >= TwoWindowsWidth && !isStairwell ? new[] { 0.25f, 0.75f } : new[] { 0.5f };
            foreach (float center in centers) {
                int place = places.OrderBy(x => Mathf.Abs(x + WindowPlan.Width * 0.5f - left - width * center)).First();
                bool isTooClose = _plan.Windows.Any(w => w.Position.y == wallY && Mathf.Abs(w.Position.x - place) <= WindowPlan.Width);
                if (!isTooClose) {
                    _plan.Windows.Add(new WindowPlan { Position = new Vector2Int(place, wallY), IsSeenFromOutside = isSeenFromOutside });
                }
            }
        }

        private List<int> FindBackPlaces(RoomPlan room, IReadOnlyCollection<FurniturePlan> added) {
            int wallY = room.Bounds.yMax;
            List<FurniturePlan> tall = _plan.Furniture.Where(f => room.Cells.Contains(f.Footprint.position)).Concat(added)
                .Where(f => f.Position.y + FurnitureShapes.Get(f.Type).Height - wallY > SillHeight)
                .ToList();
            return FindPlaces(room, wallY, Vector2Int.up)
                .Where(x => !tall.Any(f => f.Footprint.xMin < x + WindowPlan.Width && f.Footprint.xMax > x))
                .ToList();
        }

        // Левые клетки окон, которые целиком помещаются в наружную стену комнаты
        private List<int> FindPlaces(RoomPlan room, int wallY, Vector2Int outside) {
            if (!RoomsWithWindows.Contains(room.Type)) {
                return new List<int>();
            }

            return Enumerable.Range(room.Bounds.xMin + CornerDistance, Mathf.Max(0, room.Bounds.width - WindowPlan.Width - CornerDistance * 2 + 1))
                .Where(x => Enumerable.Range(x, WindowPlan.Width).All(c => IsOuterWall(room, new Vector2Int(c, wallY), outside)))
                .ToList();
        }

        private bool IsOuterWall(RoomPlan room, Vector2Int cell, Vector2Int outside) {
            return _plan.Walls.Contains(cell) && room.Cells.Contains(cell - outside) && !_plan.IsInside(cell + outside);
        }
    }
}
