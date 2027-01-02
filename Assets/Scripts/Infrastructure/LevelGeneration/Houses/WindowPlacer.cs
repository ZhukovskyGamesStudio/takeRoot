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

        // Это к окну не ставят, даже если оно ниже подоконника: закроет батарею и часть стекла
        private static readonly FurnitureType[] KeptFromWindows = { FurnitureType.ToyShelf, FurnitureType.WashingMachine, FurnitureType.MicrowaveCabinet, FurnitureType.Commode, FurnitureType.Boxes };

        // С такой шириной наружной стены одно окно смотрелось бы одиноко
        private const int TwoWindowsWidth = 9;

        // В длинных залах окна через каждые три метра
        private const int WideRoomWidth = 18, WideRoomStep = 6;

        // В школе и детском саду окна идут ровным рядом
        private const int PublicWindowStep = 5, DoorGap = 2;

        private static readonly RoomType[] RoomsWithWindows = { RoomType.LivingRoom, RoomType.Kitchen, RoomType.Bedroom, RoomType.Study, RoomType.Landing, RoomType.Stairwell, RoomType.Shop, RoomType.StaffRoom, RoomType.Corridor, RoomType.Vestibule,
            RoomType.Classroom, RoomType.Toilets, RoomType.Canteen, RoomType.CanteenKitchen, RoomType.Gym, RoomType.ChangingRoom, RoomType.Library, RoomType.Playroom, RoomType.Dormitory, RoomType.MusicHall, RoomType.MedicalRoom, RoomType.Laundry };

        private readonly HousePlan _plan;

        public WindowPlacer(HousePlan plan) {
            _plan = plan;
        }

        public void PlaceAll() {
            foreach (RoomPlan room in _plan.Rooms) {
                PlaceFront(room);
                PlaceBack(room);
                if (_plan.IsEndOn) {
                    PlaceSide(room, room.Bounds.xMin - 1, Vector2Int.left);
                    PlaceSide(room, room.Bounds.xMax, Vector2Int.right);
                }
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

            // У супермаркета спереди витрины
            if (_plan.IsSupermarket) {
                return;
            }

            List<int> places = FindPlaces(room, room.Bounds.yMin - 1, Vector2Int.down);
            if (_plan.IsPublic) {
                // Над дверью вывеска, рядом фонарь
                places.RemoveAll(IsByEntrance);
                _plan.Windows.AddRange(places.Intersect(_plan.FrontWindows).Select(x => new WindowPlan { Position = new Vector2Int(x, room.Bounds.yMin - 1), IsSeenFromOutside = true }));
                return;
            }

            Place(places, room.Bounds.yMin - 1, true, room.Type == RoomType.Stairwell);
        }

        private bool IsByEntrance(int x) => _plan.Passages.Any(p => p.IsEntrance && x + WindowPlan.Width > p.Area.xMin - DoorGap && x < p.Area.xMax + DoorGap);

        private void PlaceBack(RoomPlan room) {
            // На дальней стене спортзала шведские стенки
            if (room.Type == RoomType.Gym) {
                return;
            }

            // Вход с дальней стороны: в подъезде на первом этаже вместо окна дверь
            if (_plan.IsFromBehind && room.Type == RoomType.Stairwell && _plan.Passages.Any(p => p.IsEntrance && room.Cells.Contains(p.Area.position + Vector2Int.down))) {
                return;
            }

            Place(FindBackPlaces(room, new FurniturePlan[0]), room.Bounds.yMax, false);
        }

        // Ближе к середине наружного куска боковой стены
        private void PlaceSide(RoomPlan room, int wallX, Vector2Int outside) {
            if (!RoomsWithWindows.Contains(room.Type)) {
                return;
            }

            float middle = room.Bounds.center.y - WindowPlan.Width * 0.5f;
            foreach (int y in Enumerable.Range(room.Bounds.yMin, room.Bounds.height - WindowPlan.Width + 1).OrderBy(y => Mathf.Abs(y - middle))) {
                RectInt window = new(wallX, y, 1, WindowPlan.Width);
                if (window.GetCells().All(c => IsOuterWall(room, c, outside))) {
                    _plan.SideWindows.Add(window);
                    return;
                }
            }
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

            int count = _plan.IsPublic || _plan.IsSupermarket ? Mathf.Max(1, Mathf.FloorToInt(width / PublicWindowStep)) : width >= WideRoomWidth ? Mathf.FloorToInt(width / WideRoomStep) : width >= TwoWindowsWidth && !isStairwell ? 2 : 1;
            float[] centers = Enumerable.Range(0, count).Select(i => (i + 0.5f) / count).ToArray();
            foreach (float center in centers) {
                // Из двух равных мест то, что ближе к середине дома: так окна стоят друг под другом и зеркально
                int place = places.OrderBy(x => Mathf.Abs(x + WindowPlan.Width * 0.5f - left - width * center)).ThenBy(x => Mathf.Abs(x + WindowPlan.Width * 0.5f - _plan.Size.x * 0.5f)).First();
                bool isTooClose = _plan.Windows.Any(w => w.Position.y == wallY && Mathf.Abs(w.Position.x - place) <= WindowPlan.Width);
                if (!isTooClose) {
                    _plan.Windows.Add(new WindowPlan { Position = new Vector2Int(place, wallY), IsSeenFromOutside = isSeenFromOutside });
                }
            }
        }

        private List<int> FindBackPlaces(RoomPlan room, IReadOnlyCollection<FurniturePlan> added) {
            int wallY = room.Bounds.yMax;
            List<FurniturePlan> tall = _plan.Furniture.Where(f => room.Cells.Contains(f.Footprint.position)).Concat(added)
                .Where(f => f.Position.y + FurnitureShapes.Get(f.Type).Height - wallY > (KeptFromWindows.Contains(f.Type) ? 0f : SillHeight))
                .ToList();
            return FindPlaces(room, wallY, Vector2Int.up)
                .Where(x => !_plan.IsPublic && !_plan.IsFromBehind || !_plan.AllStairs.Any(s => s.IsHidingWall(wallY) && s.Area.xMin < x + WindowPlan.Width && s.Area.xMax > x))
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
