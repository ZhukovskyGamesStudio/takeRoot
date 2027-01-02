using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    // Двухэтажный детский сад на четыре группы. У каждой своя раздевалка, игровая, спальня и туалет, посередине вход, кухня и лестница
    public class KindergartenGenerator : PublicBuildingGenerator {
        private const int FrontDepth = 12, FrontWall = FrontDepth + 1, BackDepth = 11, BackRoom = FrontWall + 1, BackWall = BackRoom + BackDepth;

        // Крыло одной группы и середина между крыльями
        private const int PlayroomWidth = 18, ToiletsWidth = 6, DormitoryWidth = 15, CloakroomWidth = 9, WingWall = 26, MiddleWidth = 28, Middle = WingWall + 1;

        private static readonly int[] Windows = new[] { 2, 8, 14, 21, Middle + 1, Middle + 6, Middle + 12, Middle + 19, Middle + 24 }.Concat(new[] { 2, 8, 14, 21 }.Select(x => 2 * Middle + MiddleWidth - x - WindowPlan.Width)).ToArray();

        public static readonly Vector2Int Size = new(2 * Middle + MiddleWidth, BackWall + 1);

        // За площадкой остаётся место: под ней в подвале вдоль стены идут магистрали
        private const int BehindStairs = 2;
        public static readonly RectInt Stairs = new(Middle + 8, BackWall - BehindStairs - StairsPlan.DoubleDepth, StairsPlan.WideWidth, StairsPlan.DoubleDepth);

        public KindergartenGenerator(Random random) : base(random) {
        }

        protected override int StoreysCount => 2;

        protected override HousePlan CreateStorey(int storey) {
            HousePlan plan = new() { Scheme = HouseScheme.Kindergarten, Size = Size, FrontWindows = Windows };
            AddGroup(plan, false, storey);
            AddGroup(plan, true, storey + 1);
            AddStairs(plan, storey);
            if (storey == 0) {
                AddEntrance(plan);
            } else {
                AddMusicHall(plan);
            }

            return plan;
        }

        // Из раздевалки двери в игровую и туалет, из игровой в спальню
        private static void AddGroup(HousePlan plan, bool isRight, int lockers) {
            int At(int x, int width) => isRight ? Size.x - x - width : x;
            Side Mirror(Side side) => !isRight ? side : side == Side.West ? Side.East : Side.West;
            void PutAt(FurnitureType type, int x, int y, Side wall = Side.None) => Put(plan, type, At(x, FurnitureShapes.Get(type).Width), y, wall is Side.West or Side.East ? Mirror(wall) : wall, lockers);

            AddRoom(plan, RoomType.Playroom, new RectInt(At(1, PlayroomWidth), 1, PlayroomWidth, FrontDepth));
            AddRoom(plan, RoomType.Toilets, new RectInt(At(20, ToiletsWidth), 1, ToiletsWidth, FrontDepth));
            AddRoom(plan, RoomType.Dormitory, new RectInt(At(1, DormitoryWidth), BackRoom, DormitoryWidth, BackDepth));
            AddRoom(plan, RoomType.Cloakroom, new RectInt(At(17, CloakroomWidth), BackRoom, CloakroomWidth, BackDepth));
            foreach (int x in new[] { 4, 17, 22 }) {
                AddDoor(plan, At(x, DoorWidth), FrontWall);
            }

            AddArch(plan, new RectInt(At(WingWall, 1), BackRoom, 1, ArchWidth));
            foreach (int x in new[] { 3, 8, 13 }) {
                foreach (int y in new[] { 1, 5 }) {
                    PutAt(FurnitureType.KidsTable, x, y);
                }
            }

            foreach (int x in new[] { 1, 7, 10 }) {
                PutAt(FurnitureType.ToyShelf, x, FrontDepth, Side.North);
            }

            PutAt(FurnitureType.OfficeTable1, 14, FrontDepth - 1);
            PutAt(FurnitureType.ChairFront, 15, FrontDepth);
            foreach (int x in new[] { 7, 9 }) {
                PutAt(FurnitureType.Carpet, x, FrontDepth - 3);
            }

            foreach (int x in new[] { 1, 6, 11 }) {
                foreach (int row in Enumerable.Range(0, 3)) {
                    PutAt(FurnitureType.KidsCots, x, BackRoom + row * 4);
                }
            }

            foreach (int x in new[] { 17, 20, 23 }) {
                PutAt(FurnitureType.KidsLockers, x, BackWall - 1, Side.North);
            }

            foreach (int x in new[] { 17, 20 }) {
                PutAt(FurnitureType.KidsLockers, x, BackRoom + 5);
            }

            foreach (int y in new[] { 1, 3, 5, 7 }) {
                PutAt(FurnitureType.Toilet, 24, y, Side.East);
                PutAt(FurnitureType.Sink, 20, y + 1, Side.West);
            }
        }

        // Общий коридор между крыльями, лестница у дальней стены, по бокам от неё служебные комнаты
        private void AddStairs(HousePlan plan, int storey) {
            const int corridorDepth = 4, serviceWidth = 7, stairsWidth = 12;
            int service = BackRoom + corridorDepth + 1, serviceDepth = BackWall - service, right = Middle + MiddleWidth - serviceWidth, stairs = Middle + serviceWidth + 1;
            AddRoom(plan, RoomType.Corridor, new RectInt(Middle, BackRoom, MiddleWidth, corridorDepth), new RectInt(stairs, BackRoom + corridorDepth, stairsWidth, serviceDepth + 1));
            ApartmentSection.AddStairs(plan, Stairs, false, storey, storey == StoreysCount - 1);
            AddRoom(plan, storey == 0 ? RoomType.Laundry : RoomType.Storeroom, new RectInt(Middle, service, serviceWidth, serviceDepth));
            AddRoom(plan, storey == 0 ? RoomType.StaffRoom : RoomType.Study, new RectInt(right, service, serviceWidth, serviceDepth));
            AddDoor(plan, Middle + 3, service - 1);
            AddDoor(plan, right + 2, service - 1);
            foreach (int x in new[] { 0, 2 }) {
                Put(plan, storey == 0 ? FurnitureType.WashingMachine : FurnitureType.HumanShelfes, Middle + x, BackWall - 1, Side.North);
            }

            Put(plan, FurnitureType.HumanShelfes, Middle + 5, BackWall - 1, Side.North);
            Put(plan, FurnitureType.OfficeBookshelf1, right + 4, BackWall - 1, Side.North);
            PutDesk(plan, right + 1, BackWall - 3);
        }

        private void AddEntrance(HousePlan plan) {
            const int kitchenWidth = 10, hallWidth = 6;
            RectInt kitchen = new(Middle, 1, kitchenWidth, FrontDepth), hall = new(kitchen.xMax + 1, 1, hallWidth, FrontDepth);
            RectInt medical = new(hall.xMax + 1, 1, MiddleWidth - kitchenWidth - hallWidth - 2, FrontDepth);
            AddRoom(plan, RoomType.CanteenKitchen, kitchen);
            PutKitchen(plan, kitchen);
            AddDoor(plan, kitchen.xMin + 2, FrontWall);

            AddRoom(plan, RoomType.Vestibule, hall);
            AddDoor(plan, hall.xMin + 2, 0, true);
            AddArch(plan, new RectInt(hall.xMin + 1, FrontWall, 4, 1));
            Put(plan, FurnitureType.ClothesHanger, hall.xMax - 1, 9, Side.East);
            Put(plan, FurnitureType.ClothesHanger, hall.xMax - 1, 6, Side.East);
            Put(plan, FurnitureType.SofaSide2, hall.xMin, 5, Side.West, isMirrored: true);

            AddRoom(plan, RoomType.MedicalRoom, medical);
            AddDoor(plan, medical.xMin + 2, FrontWall);
            Put(plan, FurnitureType.Bed, medical.xMax - 2, 5, Side.East);
            Put(plan, FurnitureType.HumanShelfes, medical.xMax - 2, FrontDepth, Side.North);
            Put(plan, FurnitureType.Sink, medical.xMin, 9, Side.West);
            PutDesk(plan, medical.xMin + 1, 4);
        }

        // Скамейки вдоль стены, посередине ковёр
        private static void AddMusicHall(HousePlan plan) {
            AddRoom(plan, RoomType.MusicHall, new RectInt(Middle, 1, MiddleWidth, FrontDepth));
            AddDoor(plan, Middle + 6, FrontWall);
            AddDoor(plan, Middle + 20, FrontWall);
            foreach (int x in new[] { 1, 10, 14, 23 }) {
                Put(plan, FurnitureType.GymBench, Middle + x, FrontDepth, Side.North);
            }

            foreach (int x in new[] { 11, 13, 15 }) {
                Put(plan, FurnitureType.Carpet, Middle + x, 5);
            }
        }
    }
}
