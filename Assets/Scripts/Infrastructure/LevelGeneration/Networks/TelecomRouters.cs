using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Кому провели интернет и где у него висит роутер
    public static class TelecomRouters {
        // Среди пожилых интернет есть у каждого третьего, у остальных только телевизор
        private const int PensionersWithInternet = 3;

        private static readonly RoomType[] Rooms = { RoomType.Hall, RoomType.StaffRoom, RoomType.LivingRoom, RoomType.Study, RoomType.Storeroom, RoomType.Landing, RoomType.Bedroom, RoomType.Kitchen, RoomType.Shop };

        // number отличает соседей друг от друга: случайных чисел в сетях нет
        public static bool HasInternet(Household household, int number) => household.IsLivedIn() && (household != Household.Pensioners || number % PensionersWithInternet == 0);

        // Прихожая, у магазина комната персонала, поближе к входу. null — видного места нет нигде
        public static Vector2Int? FindPlace(HousePlan plan, Vector2 door, ICollection<Vector2Int> taken) {
            WallSpace space = new(plan);
            foreach (RoomPlan room in plan.Rooms.Where(r => System.Array.IndexOf(Rooms, r.Type) >= 0).OrderBy(r => System.Array.IndexOf(Rooms, r.Type)).ThenBy(r => (r.Bounds.center - door).sqrMagnitude)) {
                List<Vector2Int> places = space.GetVisibleWalls(room).Where(w => !taken.Contains(w) && space.IsFree(room, WallItemType.WallRouter, w, 0)).ToList();
                if (places.Count > 0) {
                    return places.OrderBy(p => (p + Vector2.one / 2f - door).sqrMagnitude).ThenBy(p => p.x).First();
                }
            }

            return null;
        }

        public static HouseNode Hang(HousePlan plan, Vector2Int place, int flat, HashSet<Vector2Int> taken) {
            WallItemPlan item = new() { Type = WallItemType.WallRouter, Position = place };
            plan.WallItems.Add(item);
            taken.Add(place);
            return new HouseNode { Type = HouseNodeType.Router, Position = place, Height = RoomWiring.GetMiddle(WallItemType.WallRouter), Flat = flat, Item = item };
        }
    }
}
