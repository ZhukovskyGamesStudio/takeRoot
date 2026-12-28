using System.Linq;
using Random = System.Random;

namespace LevelGeneration {
    // Обставляет дом, квартиру или магазин целиком: каждую комнату тем, кто в таких разбирается
    public class HouseFurnisher {
        private readonly Random _random;

        public HouseFurnisher(Random random) {
            _random = random;
        }

        // false — в какую-то комнату не поместилось главное, и дом нужно собрать заново
        public bool TryFurnish(HousePlan plan) {
            FurniturePlacer placer = new(plan, _random);
            HomeFurnisher home = new(plan, placer, _random);
            ShopFurnisher shop = new(plan, placer, _random);
            UtilityFurnisher utility = new(plan, placer, _random);
            bool isFurnished = plan.Rooms.All(room => (room.Type switch {
                RoomType.Shop or RoomType.Storeroom or RoomType.StaffRoom => shop,
                RoomType.Garage or RoomType.Shed or RoomType.Transformer or RoomType.Workshop => utility,
                _ => plan.IsShop ? shop : (RoomFurnisher)home
            }).TryFurnish(room));
            if (isFurnished && !plan.IsUtility) {
                home.PlaceWashingMachine();
            }

            return isFurnished;
        }
    }
}
