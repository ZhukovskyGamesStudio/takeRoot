using System.Linq;
using Random = System.Random;

namespace LevelGeneration {
    // Подвал под готовым домом. Зовут, когда все этажи обставлены, но сетей ещё нет
    public static class BasementGenerator {
        private const float LowRiseChance = 0.9f, CellarChance = 0.55f;

        // Кладовые жильцов бывают в пятиэтажках не везде: в остальных под домом только техподполье
        private const float StoragesChance = 0.4f;

        // house — первый этаж
        public static void TryAdd(HousePlan house) {
            Random random = new(GetSeed(house));
            if (house.IsPrivate) {
                if (random.Chance(CellarChance)) {
                    new CellarPlanner(house, random).TryAdd();
                }

                return;
            }

            BasementLayout layout = Pick(house, random);
            if (layout == null) {
                return;
            }

            layout.Build();
            HousePlan basement = layout.Plan;
            basement.BuildWalls();
            house.Basement = basement;
            house.StairsBelow.AddRange(basement.Stairs);
            StairwellClearer.Clear(house);
            new BasementFurnisher(basement, new FurniturePlacer(basement, random), random, house).FurnishAll();
            new BasementLampsPlacer(basement).PlaceAll();
        }

        private static BasementLayout Pick(HousePlan house, Random random) {
            return house.Scheme switch {
                HouseScheme.School => new SchoolBasement(house, random),
                HouseScheme.Kindergarten => new KindergartenBasement(house, random),
                // Магистралям нужна глухая дальняя стена вдоль всего дома, а там лестницы
                HouseScheme.Apartments when house.IsFromBehind => null,
                HouseScheme.Apartments when house.IsLowRise && !random.Chance(LowRiseChance) => null,
                HouseScheme.Apartments => PickApartments(house, random),
                _ => null
            };
        }

        private static BasementLayout PickApartments(HousePlan house, Random random) {
            bool hasStorages = house.IsLowRise || !house.IsTall && random.Chance(StoragesChance);
            return house.IsEndOn ? new EndOnBasement(house, random, hasStorages)
                : house.IsLowRise ? new LowRiseBasement(house, random)
                : new FrontBasement(house, random, hasStorages);
        }

        // Своя случайность, из самого дома: общий Random подвал не сдвигает, и всё, что над землёй, остаётся прежним
        private static int GetSeed(HousePlan house) {
            unchecked {
                int seed = house.Size.x * 397 + house.Size.y;
                foreach (FurniturePlan item in house.AllStoreys.SelectMany(s => s.Furniture)) {
                    seed = ((seed * 31 + (int)item.Type) * 31 + item.Position.x) * 31 + item.Position.y;
                }

                return seed;
            }
        }
    }
}