using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    // Комнаты подвала: лестницы, проход с магистралями вдоль всего дома, узел ввода, щитовая, кладовые.
    // Проходные комнаты — BasementPassage: мебели в них нет, их стены отданы трубам
    public abstract class BasementLayout {
        protected const int DoorWidth = 2, ArchWidth = 3;

        // Клеть вместе со стенкой
        private const float CageStep = 4.7f;

        public readonly HousePlan Plan;
        protected readonly HousePlan House;
        protected readonly Random Random;

        protected BasementLayout(HousePlan house, Random random) {
            House = house;
            Random = random;
            Plan = new HousePlan {
                IsBasement = true, Size = house.Size, Scheme = house.Scheme, Entrances = house.Entrances, SectionLength = house.SectionLength,
                IsLowRise = house.IsLowRise, IsTall = house.IsTall
            };
        }

        public abstract void Build();

        protected int Sections => ((House.IsEndOn ? House.Size.y : House.Size.x) - 1) / House.SectionLength;

        // Сети входят в среднюю секцию: от неё до концов дома ближе всего
        protected int MainSection => Sections / 2;

        protected void AddRoom(RoomType type, params RectInt[] parts) => Plan.Rooms.Add(new RoomPlan(type, parts));

        protected void AddDoor(RectInt area, FurnitureType door = FurnitureType.BasementDoor) {
            Plan.Passages.Add(new PassagePlan { Area = area, HasDoor = true, Door = door });
        }

        protected void AddArch(RectInt area) => Plan.Passages.Add(new PassagePlan { Area = area });

        // Ряд кладовых жильцов: дощатые двери в одной стене doorY
        protected void AddCages(BasementFrame frame, int x, int y, int width, int depth, int doorY) {
            int count = Mathf.Max(1, Mathf.RoundToInt((width + 1) / CageStep)), free = width - (count - 1);
            for (int i = 0; i < count; i++) {
                int cage = free / count + (i < free % count ? 1 : 0);
                AddRoom(RoomType.BasementStorage, frame.At(x, y, cage, depth));
                AddDoor(frame.At(x + Random.Range(0, cage - DoorWidth), doorY, DoorWidth, 1), FurnitureType.StorageDoor);
                x += cage + 1;
            }
        }

        // Большое помещение без кладовых: общий склад или пустое техподполье
        protected RoomType PickOpenRoom() => Random.Chance(0.45f) ? RoomType.BasementStorage : RoomType.BasementPassage;
    }
}