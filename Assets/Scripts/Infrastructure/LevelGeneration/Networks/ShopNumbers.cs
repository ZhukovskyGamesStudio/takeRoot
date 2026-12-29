using System.Collections.Generic;
using System.Linq;

namespace LevelGeneration {
    // У магазина на первом этаже жилого дома свой щиток, а Flat у его комнат ноль, как у подъезда.
    // Поэтому магазины считают от минус единицы вниз слева направо: -1, -2 и так далее
    public static class ShopNumbers {
        public static Dictionary<RoomPlan, int> Get(HousePlan plan) {
            Dictionary<RoomPlan, int> numbers = new();
            foreach (RoomPlan room in plan.Rooms.Where(r => r.IsInShop).OrderBy(r => r.Type != RoomType.Shop).ThenBy(r => r.Bounds.xMin).ThenBy(r => r.Bounds.yMin)) {
                if (!numbers.ContainsKey(room)) {
                    Mark(plan, room, numbers.Values.DefaultIfEmpty().Min() - 1, numbers);
                }
            }

            return numbers;
        }

        // Вместе со всеми комнатами, куда из этой ведут двери
        private static void Mark(HousePlan plan, RoomPlan room, int number, Dictionary<RoomPlan, int> numbers) {
            numbers[room] = number;
            foreach (PassagePlan passage in plan.Passages.Where(p => HousePart.IsBeside(p, room))) {
                foreach (RoomPlan next in plan.Rooms.Where(r => r.IsInShop && !numbers.ContainsKey(r) && HousePart.IsBeside(passage, r)).ToList()) {
                    Mark(plan, next, number, numbers);
                }
            }
        }
    }
}
