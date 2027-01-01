using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    // Подъезд: в тамбур на две квартиры выставляют то, что дома мешает, а на лестнице стоит разве что ничейное
    public class CommonFurnisher : RoomFurnisher {
        private const float TambourChance = 0.75f, SecondThingChance = 0.45f;
        private const int WallGap = 3;
        private const float StrollerChance = 0.25f, LadderChance = 0.08f;
        private const float ChairChance = 0.3f, BicycleChance = 0.3f, PlantChance = 0.6f;

        private static readonly FurnitureType[] Stored = { FurnitureType.ShoeBench, FurnitureType.Stroller, FurnitureType.Stroller, FurnitureType.Bicycle, FurnitureType.Boxes };

        public CommonFurnisher(HousePlan plan, FurniturePlacer placer, Random random) : base(plan, placer, random) { }

        public void FurnishAll() {
            foreach (RoomPlan room in Plan.Rooms.Where(r => r.Flat == 0 && r.Type is RoomType.Tambour or RoomType.Stairwell)) {
                TryFurnish(room);
            }
        }

        public override bool TryFurnish(RoomPlan room) {
            if (room.Type == RoomType.Tambour) {
                if (Random.Chance(TambourChance)) {
                    FurnitureType first = Random.Pick(Stored);
                    Placer.TryPlace(room, FurnitureSets.AtBackWall(first));
                    Chance(SecondThingChance, room, FurnitureSets.AtBackWall(Random.Pick(Stored.Where(t => t != first).ToArray())));
                }

                return true;
            }

            // Почтовые ящики на первом этаже каждого подъезда: на стене тамбура, у дальней стены, а если там двери и лестница, то стойкой у боковой. Рядом с лифтом тесно, там они в холле за лестницей
            if (Plan.Passages.Any(p => p.IsEntrance)) {
                RoomPlan porch = Plan.Rooms.FirstOrDefault(r => r.Type == RoomType.Porch && IsBeside(r, room)) ?? FindHall(room);
                FurnitureGroup atSide = new FurnitureGroup().Add(FurnitureType.MailboxesFloor, 0, 0, Side.West).KeepClear(0, -1, 3);
                if (porch != null) {
                    int width = WallItemShapes.Get(WallItemType.Mailboxes).Width;
                    Plan.WallItems.Add(new WallItemPlan { Type = WallItemType.Mailboxes, Position = new Vector2Int(porch.Bounds.xMin + (porch.Bounds.width - width) / 2, porch.Bounds.yMax) });
                } else if (!Placer.TryPlace(room, FurnitureSets.AtBackWall(FurnitureType.MailboxesFloor))) {
                    TryPlaceAnySide(room, atSide, p => p.y < room.Bounds.yMin + WallGap ? float.NegativeInfinity : 0f);
                }

                Chance(StrollerChance, room, FurnitureSets.AtBackWall(FurnitureType.Stroller));
            }

            Chance(LadderChance, room, FurnitureSets.AtBackWall(FurnitureType.Stepladder));
            // Стул для курильщика, велосипед и цветок, который дома разросся
            // У ближней стены его ножки закрыла бы плита соседней кухни, и он стоял бы как на ней
            Chance(ChairChance, room, new FurnitureGroup().Add(FurnitureType.ChairSide, 0, 0, Side.West), p => p.y < room.Bounds.yMin + WallGap ? float.NegativeInfinity : 0f);
            Chance(BicycleChance, room, FurnitureSets.AtBackWall(FurnitureType.Bicycle));
            Chance(PlantChance, room, FurnitureSets.AtBackWall(Random.Chance(0.5f) ? FurnitureType.Ficus : FurnitureType.Sansevieria));
            return true;
        }

        private RoomPlan FindHall(RoomPlan stairwell) => Plan.LiftEntrances.Any(l => stairwell.Cells.Contains(l.position))
            ? Plan.Rooms.Find(r => r.Type == RoomType.Tambour && r.Bounds.Contains(new Vector2Int(stairwell.Bounds.xMin, stairwell.Bounds.yMax + 1)))
            : null;

        // Тамбур этого подъезда, а не соседнего
        private static bool IsBeside(RoomPlan porch, RoomPlan stairwell) => porch.Bounds.yMin < stairwell.Bounds.yMax && porch.Bounds.yMax > stairwell.Bounds.yMin;
    }
}
