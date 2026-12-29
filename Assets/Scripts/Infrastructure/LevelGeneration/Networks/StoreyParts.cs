using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Этаж дома с подъездами, разобранный на квартиры, магазины и подъезды
    public class StoreyParts {
        public readonly HousePlan Plan;

        // Квартиры и магазины
        public readonly List<HousePart> Flats = new();

        // Подъезд каждой секции: лестница, тамбуры, лифт
        public readonly List<HousePart> Commons = new();

        public StoreyParts(HousePlan plan) {
            Plan = plan;
            int sections = GetAlong(plan, plan.Size) / plan.SectionLength;
            Dictionary<RoomPlan, int> shops = ShopNumbers.Get(plan);
            ILookup<int, RoomPlan> common = plan.Rooms.Where(r => r.Flat == 0 && !r.IsInShop).ToLookup(r => GetSection(plan, new[] { r }));
            List<IGrouping<int, RoomPlan>> flats = plan.Rooms.Where(r => r.Flat != 0 || r.IsInShop).GroupBy(r => shops.GetValueOrDefault(r, r.Flat)).ToList();
            List<HousePart> parts = HousePart.Cut(plan, Enumerable.Range(0, sections).Select(s => common[s].ToList()).Concat(flats.Select(f => f.ToList())));
            for (int i = 0; i < parts.Count; i++) {
                HousePart part = parts[i];
                if (i < sections) {
                    part.Section = i;
                    Commons.Add(part);
                    continue;
                }

                part.Flat = flats[i - sections].Key;
                part.Section = GetSection(plan, part.Plan.Rooms);
                part.Entrance = part.Plan.Passages.Find(p => p.IsToShop) ?? part.Plan.Passages.First(p => p.HasDoor && Commons[part.Section].Plan.Passages.Contains(p));
                Flats.Add(part);
            }
        }

        // Вдоль дома: у того, что торцом к нам, это вверх по экрану
        public static int GetAlong(HousePlan house, Vector2Int cell) => house.IsEndOn ? cell.y : cell.x;

        private static int GetSection(HousePlan plan, IReadOnlyCollection<RoomPlan> rooms) {
            Vector2 center = new(rooms.Average(r => r.Bounds.center.x), rooms.Average(r => r.Bounds.center.y));
            return (int)(plan.IsEndOn ? center.y : center.x) / plan.SectionLength;
        }
    }
}
