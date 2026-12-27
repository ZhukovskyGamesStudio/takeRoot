using System.Linq;
using Random = System.Random;

namespace LevelGeneration {
    // Подъезд: в тамбур на две квартиры выставляют то, что дома мешает, а на лестнице стоит разве что ничейное
    public class CommonFurnisher : RoomFurnisher {
        private const float TambourChance = 0.75f, SecondThingChance = 0.45f;
        private const float ChairChance = 0.3f, JunkChance = 0.25f;

        private static readonly FurnitureType[] Stored = { FurnitureType.ShoeBench, FurnitureType.HumanShelfes, FurnitureType.HumanShelfes, FurnitureType.HumanCrate, FurnitureType.Drawer };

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

            // Стул для курильщика и чья-то коробка в углу
            Chance(ChairChance, room, new FurnitureGroup().Add(FurnitureType.ChairSide, 0, 0, Side.West));
            Chance(JunkChance, room, FurnitureSets.InCorner(FurnitureType.HumanCrate));
            return true;
        }
    }
}
