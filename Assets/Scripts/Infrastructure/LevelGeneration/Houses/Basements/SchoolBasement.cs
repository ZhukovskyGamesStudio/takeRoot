using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    // Технический подвал школы: под коридором магистрали, под классами узел ввода, щитовая и склады. Спортзал стоит на земле
    public class SchoolBasement : BasementLayout {
        private const int LeftEnd = 1, RightEnd = 102, EndWidth = 11, FrontDepth = 14, FrontWall = FrontDepth + 1, BackWall = 22;
        private const int ClassWidth = 16, Middle = 47, MiddleWidth = 20, SwitchroomBay = 68, SwitchroomWidth = 10;

        // Свободное место между туалетом и маршем наверх
        private const int FlightY = 13;

        public SchoolBasement(HousePlan house, Random random) : base(house, random) { }

        public override void Build() {
            Plan.Mains = new RectInt(LeftEnd + EndWidth + 1, FrontWall + 1, RightEnd - LeftEnd - EndWidth - 2, BackWall - FrontWall - 1);
            AddRoom(RoomType.BasementPassage, Plan.Mains);
            AddEnd(LeftEnd, LeftEnd + EndWidth);
            AddEnd(RightEnd, RightEnd - 1);
            foreach (int x in new[] { 13, 30, 85 }) {
                AddBay(PickOpenRoom(), x, ClassWidth);
            }

            AddBay(RoomType.BasementUtility, Middle, MiddleWidth);
            AddBay(RoomType.BasementSwitchroom, SwitchroomBay, SwitchroomWidth);
            AddBay(RoomType.BasementStorage, SwitchroomBay + SwitchroomWidth + 1, ClassWidth - SwitchroomWidth - 1);
        }

        // Под туалетами стояки и пустое место
        private void AddEnd(int x, int archX) {
            const int roomDepth = 7;
            AddRoom(RoomType.Stairwell, new RectInt(x, roomDepth + 2, EndWidth, BackWall - roomDepth - 2));
            Plan.Stairs.Add(ApartmentSection.CreateFlight(new Vector2Int(x + 2, FlightY), -1));
            AddArch(new RectInt(archX, FrontWall + 2, 1, ArchWidth));
            AddRoom(RoomType.BasementPassage, new RectInt(x, 1, EndWidth, roomDepth));
            AddDoor(new RectInt(x + EndWidth - DoorWidth, roomDepth + 1, DoorWidth, 1));
        }

        private void AddBay(RoomType type, int x, int width) {
            AddRoom(type, new RectInt(x, 1, width, FrontDepth));
            AddDoor(new RectInt(x + width - DoorWidth, FrontWall, DoorWidth, 1));
        }
    }
}