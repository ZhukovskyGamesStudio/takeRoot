using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    // Как устроена секция дома с подъездами: где подъезд, лестница и квартиры. Секции стоят вплотную, стена между ними общая
    public abstract class ApartmentSection {
        public const int Length = 50, Depth = 29;
        protected const int DoorWidth = 2, ArchWidth = 3;

        protected readonly Random Random;

        protected ApartmentSection(Random random) {
            Random = random;
        }

        public static int GetLength(int sections) => sections * Length + 1;

        public virtual int SectionLength => Length;

        public abstract Vector2Int GetSize(int sections);

        // Квартиры собираются по одной: в какой-то из попыток мебель помещается. Перегородки внутри хозяева ставят под себя
        public abstract System.Func<Household, HousePlan>[] GetFlats(int section, int storey);

        public abstract void AddCommon(HousePlan plan, int section, int storey, bool isLast);

        // Во второй комнате почти всегда спят. Кабинет бывает у пары без детей
        protected RoomType PickSecondRoom(Household household) => Random.Chance(household == Household.Couple ? 0.3f : 0.05f) ? RoomType.Study : RoomType.Bedroom;

        // Марши стоят друг за другом: с одного этажа поднимаются по дальнему, со следующего — по ближнему
        public static void AddFlights(HousePlan plan, Vector2Int near, int storey, bool isLast, int gap = 0) {
            if (!isLast) {
                plan.Stairs.Add(CreateFlight(near, storey, gap));
            }

            if (storey > 0) {
                plan.StairsBelow.Add(CreateFlight(near, storey - 1, gap));
            }
        }

        public static StairsPlan CreateFlight(Vector2Int near, int storey, int gap = 0) {
            bool isFar = storey % 2 == 0;
            RectInt area = new(near + (isFar ? Vector2Int.up * (StairsPlan.Depth + gap) : Vector2Int.zero), new Vector2Int(StairsPlan.Width, StairsPlan.Depth));
            return new StairsPlan { Area = area, IsRisingRight = isFar };
        }

        protected static void AddRoom(HousePlan plan, RoomType type, params RectInt[] parts) => plan.Rooms.Add(new RoomPlan(type, parts));

        protected static void AddShopDoor(HousePlan shop, int x) {
            shop.Passages.Add(new PassagePlan { Area = new RectInt(x, 0, DoorWidth, 1), HasDoor = true, IsEntrance = true, Door = FurnitureType.ShopDoor });
        }

        protected static PassagePlan AddPassage(HousePlan plan, RectInt area, bool isEntrance = false) {
            PassagePlan passage = new() { Area = area, HasDoor = area.height == 1, IsEntrance = isEntrance };
            plan.Passages.Add(passage);
            return passage;
        }
    }
}
