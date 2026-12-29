using System.Linq;
using Random = System.Random;

namespace LevelGeneration {
    // Гаражи, сараи, мастерские, трансформаторная будка и тепловой пункт
    public class UtilityFurnisher : RoomFurnisher {
        public UtilityFurnisher(HousePlan plan, FurniturePlacer placer, Random random) : base(plan, placer, random) { }

        public override bool TryFurnish(RoomPlan room) {
            return room.Type switch {
                RoomType.Garage => TryFurnishGarage(room),
                RoomType.Shed => TryFurnishShed(room),
                RoomType.Transformer => TryFurnishTransformer(room),
                RoomType.HeatPoint => TryFurnishHeatPoint(room),
                _ => TryFurnishWorkshop(room)
            };
        }

        // Место машины посередине свободно, вещи по краям. Кто-то гараж забил, у кого-то он почти пустой
        private bool TryFurnishGarage(RoomPlan room) {
            Chance(0.6f, room, new FurnitureGroup().Add(FurnitureType.GarageTable, 1, 0, Side.East).KeepClear(0, 0, 1, 4));
            for (int i = Random.Range(0, 2); i > 0; i--) {
                Placer.TryPlace(room, FurnitureSets.AtBackWall(FurnitureType.HumanShelfes));
            }

            for (int i = Random.Range(0, 3); i > 0; i--) {
                TryPlaceAnySide(room, FurnitureSets.InCorner(FurnitureType.HumanCrate));
            }

            Chance(0.3f, room, new FurnitureGroup().Add(FurnitureType.Barrel, 0, 0, Side.West));
            return true;
        }

        // Дрова, банки и всё, что жалко выбросить
        private bool TryFurnishShed(RoomPlan room) {
            Chance(0.65f, room, new FurnitureGroup().Add(FurnitureType.Woodpile, 0, 0, Side.North).KeepClear(0, -1, 3));
            Chance(0.5f, room, FurnitureSets.AtBackWall(FurnitureType.HumanShelfes));
            for (int i = Random.Range(0, 2); i > 0; i--) {
                TryPlaceAnySide(room, FurnitureSets.InCorner(FurnitureType.HumanCrate));
            }

            return true;
        }

        // У дальней стены шкаф рубильника и трансформатор, проход перед ними
        private bool TryFurnishTransformer(RoomPlan room) {
            FurnitureGroup cabinet = new FurnitureGroup().Add(FurnitureType.TransformerCabinet, 0, 0, Side.North).KeepClear(0, -2, 3, 2);
            if (!Placer.TryPlace(room, cabinet) || !Placer.TryPlace(room, cabinet)) {
                return false;
            }

            Plan.Furniture.FindLast(f => f.Type == FurnitureType.TransformerCabinet).View = 1;
            return true;
        }

        // Ряд теплообменников вдоль дальней стены: первый для горячей воды, остальные для отопления. Напротив два насоса, между ними проход
        private bool TryFurnishHeatPoint(RoomPlan room) {
            FurnitureGroup exchanger = new FurnitureGroup().Add(FurnitureType.HeatExchanger, 0, 0, Side.North).KeepClear(0, -2, 4, 2);
            FurnitureGroup pumps = new FurnitureGroup().Add(FurnitureType.PumpGroup, 0, 0, Side.South).KeepClear(0, 2, 4, 2);
            int left = room.Bounds.xMin + 2;
            return new[] { left, left + 6, left + 12 }.All(x => TryPlaceAt(exchanger, x)) && new[] { left, left + 12 }.All(x => TryPlaceAt(pumps, x));

            bool TryPlaceAt(FurnitureGroup group, int x) => Placer.TryPlace(room, group, p => p.x == x ? 0f : float.NegativeInfinity);
        }

        private bool TryFurnishWorkshop(RoomPlan room) {
            FurnitureGroup bench = new FurnitureGroup().Add(FurnitureType.GarageTable, 1, 0, Side.East).KeepClear(0, 0, 1, 4);
            if (!TryPlaceAnySide(room, bench)) {
                return false;
            }

            int shelves = Random.Range(1, 3);
            for (int i = 0; i < shelves; i++) {
                Placer.TryPlace(room, FurnitureSets.AtBackWall(FurnitureType.HumanShelfes));
            }

            int crates = Random.Range(1, 3);
            for (int i = 0; i < crates; i++) {
                TryPlaceAnySide(room, FurnitureSets.InCorner(FurnitureType.HumanCrate));
            }

            return true;
        }
    }
}
