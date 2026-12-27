using System.Linq;
using Random = System.Random;

namespace LevelGeneration {
    // Подъезд: в тамбур на две квартиры выставляют то, что дома мешает, а на лестнице стоит разве что ничейное
    public class CommonFurnisher : RoomFurnisher {
        private const float TambourChance = 0.75f, SecondThingChance = 0.45f;
        private const int WallGap = 3;
        private const float ChairChance = 0.3f, BicycleChance = 0.3f, PlantChance = 0.6f;

        private static readonly FurnitureType[] Stored = { FurnitureType.ShoeBench, FurnitureType.HumanShelfes, FurnitureType.Bicycle, FurnitureType.Bicycle, FurnitureType.Boxes, FurnitureType.Drawer };

        public CommonFurnisher(HousePlan plan, FurniturePlacer placer, Random random) : base(plan, placer, random) { }

        public void FurnishAll() {
            foreach (RoomPlan room in Plan.Rooms.Where(r => r.Flat == 0 && r.Type is RoomType.Tambour or RoomType.Stairwell)) {
                TryFurnish(room);
            }
        }

        public override bool TryFurnish(RoomPlan room) {
            if (room.Type == RoomType.Tambour) {
                if (Random.Chance(TambourChance)) {
                    Placer.TryPlace(room, FurnitureSets.AtBackWall(Random.Pick(Stored)));
                    Chance(SecondThingChance, room, FurnitureSets.AtBackWall(Random.Pick(Stored)));
                }

                return true;
            }

            // Стул для курильщика, велосипед и цветок, который дома разросся
            // У ближней стены его ножки закрыла бы плита соседней кухни, и он стоял бы как на ней
            Chance(ChairChance, room, new FurnitureGroup().Add(FurnitureType.ChairSide, 0, 0, Side.West), p => p.y < room.Bounds.yMin + WallGap ? float.NegativeInfinity : 0f);
            Chance(BicycleChance, room, FurnitureSets.AtBackWall(FurnitureType.Bicycle));
            Chance(PlantChance, room, FurnitureSets.AtBackWall(Random.Chance(0.5f) ? FurnitureType.Ficus : FurnitureType.Sansevieria));
            return true;
        }
    }
}
