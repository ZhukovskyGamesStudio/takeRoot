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

        // Клетки за лестницей этой секции, которые закрывают площадка и стена над ней
        public RectInt GetBehindStairs(int section) {
            RectInt stairs = GetStairsArea(section);
            return new RectInt(stairs.xMin, stairs.yMax, stairs.width, StairsPlan.CoveredBehind);
        }

        protected abstract RectInt GetStairsArea(int section);

        public abstract void AddCommon(HousePlan plan, int section, int storey, bool isLast);

        // Во второй комнате почти всегда спят. Кабинет бывает у пары без детей
        protected RoomType PickSecondRoom(Household household) => Random.Chance(household == Household.Couple ? 0.3f : 0.05f) ? RoomType.Study : RoomType.Bedroom;

        // Ступени вверх и проём от лестницы снизу на одном месте. isMirrored — первый марш справа
        public static void AddStairs(HousePlan plan, RectInt area, bool isMirrored, int storey, bool isLast) {
            if (!isLast) {
                plan.Stairs.Add(CreateStairs(area, isMirrored));
            }

            if (storey > 0) {
                plan.StairsBelow.Add(CreateStairs(area, isMirrored));
            }
        }

        public static StairsPlan CreateStairs(RectInt area, bool isMirrored) => new() { Area = area, IsDouble = true, IsRisingRight = !isMirrored };

        protected static void AddRoom(HousePlan plan, RoomType type, params RectInt[] parts) => plan.Rooms.Add(new RoomPlan(type, parts));

        protected static void AddSideDoor(HousePlan plan, RectInt area, FurnitureType type, Side outside) {
            plan.Passages.Add(new PassagePlan { Area = area, HasDoor = true, IsEntrance = true, Door = type, Outside = outside });
        }

        protected static void AddFrontDoor(HousePlan plan, RectInt area, FurnitureType type = FurnitureType.Door) {
            plan.Passages.Add(new PassagePlan { Area = area, HasDoor = true, IsEntrance = true, Door = type, Outside = area.y == 0 ? Side.South : Side.North });
        }

        protected static PassagePlan AddPassage(HousePlan plan, RectInt area, bool isEntrance = false) {
            PassagePlan passage = new() { Area = area, HasDoor = area.height == 1, IsEntrance = isEntrance };
            plan.Passages.Add(passage);
            return passage;
        }
    }
}
