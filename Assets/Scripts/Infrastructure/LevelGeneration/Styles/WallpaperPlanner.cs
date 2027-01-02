using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    // Какой отделкой достались стены каждой комнате. Зависит только от места дома и номера квартиры, поэтому у обоих игроков одинаково
    public class WallpaperPlanner {
        // Раздельный туалет отделывают вместе с ванной или просто красят
        private const float SameToiletChance = 0.6f;

        private const int MaxOldRooms = 2;

        private readonly Dictionary<RoomPlan, Wallpaper> _planned = new();

        public Wallpaper Get(PlacedHouse house, RoomPlan room, HouseStyle style) {
            if (style.WallFinishes == null) {
                return style.GetWallpaper(room.Type);
            }

            if (!_planned.ContainsKey(room)) {
                Plan(house, room, style);
            }

            return _planned[room];
        }

        // Сразу вся квартира или весь подъезд: комнаты должны сочетаться
        private void Plan(PlacedHouse house, RoomPlan room, HouseStyle style) {
            HousePlan plan = house.Plan;
            bool isCommon = plan.IsApartments && room.Flat == 0;
            int section = GetSection(plan, room), number = isCommon ? -1 - section : room.Flat;
            List<RoomPlan> rooms = plan.AllStoreys.SelectMany(p => p.Rooms).Where(r => r.Flat == room.Flat && !r.IsInShop && (!isCommon || GetSection(plan, r) == section)).ToList();
            Random random = new(house.Position.x * 83492791 ^ house.Position.y * 73856093 ^ number * 19349663);
            if (isCommon) {
                // Подъезд красят весь разом, на всех этажах одной краской
                Wallpaper paint = random.Pick(style.WallFinishes.Get(RoomType.Stairwell).Wallpapers);
                rooms.ForEach(r => _planned[r] = paint);
                return;
            }

            if (room.Household == Household.Renovation) {
                PlanRenovation(rooms, style, random);
                return;
            }

            Dictionary<RoomType, Wallpaper> first = new();
            HashSet<Wallpaper> taken = new();
            foreach (HousePlan storey in plan.AllStoreys) {
                // Сначала те комнаты, на которые смотрят остальные: прихожая раньше кладовки, ванная раньше туалета
                foreach (RoomPlan next in storey.Rooms.Where(rooms.Contains).OrderBy(r => GetSource(r.Type) != r.Type)) {
                    Wallpaper wallpaper = Pick(next, storey);
                    _planned[next] = wallpaper;
                    first.TryAdd(next.Type, wallpaper);
                    taken.Add(wallpaper);
                }
            }

            Wallpaper Pick(RoomPlan next, HousePlan storey) {
                if (first.TryGetValue(GetSource(next.Type), out Wallpaper source) && GetSource(next.Type) != next.Type && (next.Type != RoomType.Toilet || random.Chance(SameToiletChance))) {
                    return source;
                }

                RoomFinish finish = style.WallFinishes.Get(next.Type);
                IEnumerable<Wallpaper> suitable = IsForKids(next, storey) && style.WallFinishes.Kids.Count > 0 ? style.WallFinishes.Kids : finish?.Wallpapers ?? Enumerable.Empty<Wallpaper>();
                if (plan.IsPrivate && finish != null) {
                    suitable = suitable.Concat(finish.InPrivateHouses);
                }

                List<Wallpaper> all = suitable.ToList(), free = all.Where(w => !taken.Contains(w)).ToList();
                return all.Count == 0 ? style.GetWallpaper(next.Type) : random.Pick(free.Count > 0 ? free : all);
            }

            bool IsForKids(RoomPlan next, HousePlan storey) {
                return next.Type == RoomType.Bedroom && next.Household == Household.Family && storey.Furniture.All(f => f.Type != FurnitureType.BedDouble || !next.Cells.Contains(f.Position));
            }
        }

        // Стены уже ободраны и оштукатурены, старые обои остались в одной-двух комнатах
        private void PlanRenovation(List<RoomPlan> rooms, HouseStyle style, Random random) {
            rooms.ForEach(r => _planned[r] = style.GetWallpaper(r.Type));
            List<RoomPlan> old = rooms.Where(r => style.WallFinishes.Get(r.Type) != null).ToList();
            for (int i = random.Next(1, MaxOldRooms + 1); i > 0 && old.Count > 1; i--) {
                RoomPlan next = random.Pick(old);
                old.Remove(next);
                _planned[next] = random.Pick(style.WallFinishes.Get(next.Type).Wallpapers);
            }
        }

        // С чем комнату отделывают заодно
        private static RoomType GetSource(RoomType room) => room switch {
            RoomType.Toilet => RoomType.Bathroom,
            RoomType.Landing or RoomType.Pantry => RoomType.Hall,
            _ => room
        };

        private static int GetSection(HousePlan plan, RoomPlan room) {
            return plan.SectionLength == 0 ? 0 : Mathf.FloorToInt((plan.IsEndOn ? room.Bounds.center.y : room.Bounds.center.x) / plan.SectionLength);
        }
    }
}
