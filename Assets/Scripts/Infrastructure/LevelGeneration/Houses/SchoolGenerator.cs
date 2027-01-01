using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    // Трёхэтажная школа: классы окнами к нам, за ними коридор, по концам лестницы с туалетами, справа пристроен спортзал
    public class SchoolGenerator : PublicBuildingGenerator {
        private const int ClassWidth = 16, FrontDepth = 14, CorridorDepth = 6, EndWidth = 11, MiddleWidth = 20, GymWidth = 36;
        private const int FrontWall = FrontDepth + 1, BackWall = FrontWall + CorridorDepth + 1;

        private const int LeftEnd = 1, FirstClass = LeftEnd + EndWidth + 1, SecondClass = FirstClass + ClassWidth + 1, Middle = SecondClass + ClassWidth + 1;
        private const int ThirdClass = Middle + MiddleWidth + 1, FourthClass = ThirdClass + ClassWidth + 1, RightEnd = FourthClass + ClassWidth + 1, Gym = RightEnd + EndWidth + 1;

        // В классе по три окна, в середине четыре, по концам два
        private static readonly int[] Windows = new[] { FirstClass, SecondClass, ThirdClass, FourthClass }.SelectMany(x => new[] { x + 1, x + 6, x + 12 })
            .Concat(new[] { 1, 6, 12, 16 }.Select(x => Middle + x)).Concat(new[] { LeftEnd + 1, LeftEnd + 7, RightEnd + 1, RightEnd + 7 }).Concat(Enumerable.Range(0, 7).Select(i => Gym + 2 + i * 5)).ToArray();

        public static readonly Vector2Int Size = new(Gym + GymWidth + 1, BackWall + 1);

        public SchoolGenerator(Random random) : base(random) {
        }

        protected override int StoreysCount => 3;

        protected override HousePlan CreateStorey(int storey) {
            HousePlan plan = new() { Scheme = HouseScheme.School, Size = Size, FrontWindows = Windows };
            AddEnd(plan, LeftEnd, false, storey);
            AddEnd(plan, RightEnd, true, storey);
            AddCorridor(plan);
            AddClass(plan, ThirdClass);
            AddClass(plan, FourthClass);
            if (storey == 0) {
                AddCanteen(plan);
                AddVestibule(plan);
                AddGym(plan);
                return plan;
            }

            AddClass(plan, FirstClass);
            AddClass(plan, SecondClass);
            if (storey == 1) {
                AddOffices(plan);
            } else {
                AddLibrary(plan);
            }

            return plan;
        }

        // Лестница у дальней стены, перед ней туалет. На первом этаже у спортзала вместо туалета раздевалка
        private void AddEnd(HousePlan plan, int x, bool isRight, int storey) {
            const int roomDepth = 7;
            AddRoom(plan, RoomType.Stairwell, new RectInt(x, roomDepth + 2, EndWidth, BackWall - roomDepth - 2));
            ApartmentSection.AddStairs(plan, GetStairs(isRight), isRight, storey, storey == StoreysCount - 1);
            AddArch(plan, new RectInt(isRight ? x - 1 : x + EndWidth, FrontWall + 2, 1, ArchWidth));
            AddDoor(plan, storey == 0 ? x + 4 : x + EndWidth - DoorWidth, roomDepth + 1);
            RectInt room = new(x, 1, EndWidth, roomDepth);
            if (isRight && storey == 0) {
                AddRoom(plan, RoomType.ChangingRoom, room);
                Put(plan, FurnitureType.CoatRack, x, roomDepth, Side.North);
                Put(plan, FurnitureType.CoatRack, x + 6, roomDepth, Side.North);
                Put(plan, FurnitureType.GymBench, x + 1, 3);
                Put(plan, FurnitureType.GymBench, x + 6, 3);
                return;
            }

            AddRoom(plan, RoomType.Toilets, room);
            foreach (int y in new[] { 1, 3, 5 }) {
                Put(plan, FurnitureType.Toilet, isRight ? room.xMax - 2 : x, y, isRight ? Side.East : Side.West);
                Put(plan, FurnitureType.Sink, isRight ? x : room.xMax - 1, y, isRight ? Side.West : Side.East);
            }
        }

        // В дальнем углу, с другой стороны остаётся проход от коридора
        public static RectInt GetStairs(bool isRight) => new(isRight ? RightEnd + EndWidth - StairsPlan.WideWidth : LeftEnd, BackWall - StairsPlan.DoubleDepth, StairsPlan.WideWidth, StairsPlan.DoubleDepth);

        // Скамейки под окнами
        private void AddCorridor(HousePlan plan) {
            const int step = 15;
            AddRoom(plan, RoomType.Corridor, new RectInt(FirstClass, FrontWall + 1, RightEnd - 1 - FirstClass, CorridorDepth));
            for (int x = FirstClass + Random.Range(5, 9); x < RightEnd - 9; x += step + Random.Range(-2, 3)) {
                Put(plan, FurnitureType.GymBench, x, BackWall - 1, Side.North);
            }
        }

        // Три ряда парт, ученики сидят лицом к доске на дальней стене. Дверь сбоку от доски
        private void AddClass(HousePlan plan, int x) {
            const int columns = 3, rows = 4, columnStep = 5, rowStep = 3, deskWidth = 3, boardWidth = 6;
            bool isDoorOnRight = Random.Chance(0.5f);
            int At(int from, int width) => x + (isDoorOnRight ? from : ClassWidth - from - width);
            AddRoom(plan, RoomType.Classroom, new RectInt(x, 1, ClassWidth, FrontDepth));
            AddDoor(plan, At(13, DoorWidth), FrontWall);
            foreach (int column in Enumerable.Range(0, columns)) {
                foreach (int row in Enumerable.Range(0, rows)) {
                    Put(plan, FurnitureType.SchoolDesk, At(1 + column * columnStep, deskWidth), 1 + row * rowStep);
                }
            }

            PutDesk(plan, At(5, deskWidth), FrontDepth - 1);
            Put(plan, Random.Chance(0.5f) ? FurnitureType.OfficeBookshelf1 : FurnitureType.OfficeBookshelf2, At(0, deskWidth), FrontDepth, Side.North);
            Hang(plan, WallItemType.SchoolBoard, At(4, boardWidth), FrontWall);
        }

        private void AddCanteen(HousePlan plan) {
            const int kitchenWidth = 10;
            RectInt kitchen = new(FirstClass, 1, kitchenWidth, FrontDepth), hall = new(kitchen.xMax + 1, 1, Middle - 2 - kitchen.xMax, FrontDepth);
            AddRoom(plan, RoomType.CanteenKitchen, kitchen);
            PutKitchen(plan, kitchen);
            AddDoor(plan, kitchen.xMin + 2, FrontWall);
            // Раздача
            AddArch(plan, new RectInt(kitchen.xMax, 6, 1, ArchWidth));
            AddRoom(plan, RoomType.Canteen, hall);
            AddDoor(plan, hall.xMin + 13, FrontWall);
            foreach (int x in new[] { 2, 9, 16 }) {
                foreach (int y in new[] { 2, 6, 10 }) {
                    Put(plan, FurnitureType.CanteenTable, hall.xMin + x, y);
                }
            }
        }

        // Гардероб по обе стороны от прохода
        private void AddVestibule(HousePlan plan) {
            const int side = 8, rackWidth = 4, archWidth = 6;
            AddRoom(plan, RoomType.Vestibule, new RectInt(Middle, 1, MiddleWidth, FrontDepth));
            AddDoor(plan, Middle + MiddleWidth / 2 - 1, 0, true);
            AddArch(plan, new RectInt(Middle + (MiddleWidth - archWidth) / 2, FrontWall, archWidth, 1));
            foreach (int x in new[] { Middle, Middle + rackWidth, Middle + MiddleWidth - side, Middle + MiddleWidth - rackWidth }) {
                foreach (int y in new[] { 4, 9 }) {
                    Put(plan, FurnitureType.CoatRack, x, y);
                }
            }

            Put(plan, FurnitureType.GymBench, Middle + 1, FrontDepth, Side.North);
            Put(plan, FurnitureType.GymBench, Middle + MiddleWidth - 1 - rackWidth, FrontDepth, Side.North);
        }

        // Учительская и кабинет директора
        private void AddOffices(HousePlan plan) {
            const int teachersWidth = 10;
            int director = Middle + teachersWidth + 1;
            AddRoom(plan, RoomType.StaffRoom, new RectInt(Middle, 1, teachersWidth, FrontDepth));
            AddDoor(plan, Middle + 7, FrontWall);
            foreach (int x in new[] { 1, 6 }) {
                foreach (int y in new[] { 3, 8 }) {
                    PutDesk(plan, Middle + x, y);
                }
            }

            Put(plan, FurnitureType.OfficeBookshelf1, Middle, FrontDepth, Side.North);
            Put(plan, FurnitureType.OfficeBookshelf2, Middle + 3, FrontDepth, Side.North);
            AddRoom(plan, RoomType.Study, new RectInt(director, 1, MiddleWidth - teachersWidth - 1, FrontDepth));
            AddDoor(plan, director + 4, FrontWall);
            Put(plan, FurnitureType.OfficeBookshelf1, director, FrontDepth, Side.North);
            PutDesk(plan, director + 3, 7);
            Put(plan, FurnitureType.Carpet, director + 3, 3);
            Put(plan, FurnitureType.SofaSide1, director + 7, 1, Side.East);
        }

        // Стеллажи у дальней стены и посреди зала, у окон столы для чтения
        private void AddLibrary(HousePlan plan) {
            const int shelfRow = 9;
            AddRoom(plan, RoomType.Library, new RectInt(Middle, 1, MiddleWidth, FrontDepth));
            AddDoor(plan, Middle + 9, FrontWall);
            foreach (int x in new[] { 0, 3, 14, 17 }) {
                Put(plan, x % 2 == 0 ? FurnitureType.OfficeBookshelf1 : FurnitureType.OfficeBookshelf2, Middle + x, FrontDepth, Side.North);
            }

            foreach (int x in new[] { 1, 15 }) {
                Put(plan, FurnitureType.Bookshelf, Middle + x, shelfRow);
            }

            PutDesk(plan, Middle + 8, shelfRow);
            foreach (int x in new[] { 1, 8, 14 }) {
                Put(plan, FurnitureType.ChairSide, Middle + x, 3);
                Put(plan, FurnitureType.TableDining, Middle + x + 1, 3);
                plan.Furniture.Add(new FurniturePlan { Type = FurnitureType.ChairSide, Position = new Vector2Int(Middle + x + 4, 3), IsMirrored = true });
            }
        }

        // Шведские стенки и кольца на дальней стене, между ними скамейки запасных. Окна только с нашей стороны
        private void AddGym(HousePlan plan) {
            AddRoom(plan, RoomType.Gym, new RectInt(Gym, 1, GymWidth, BackWall - 1));
            AddArch(plan, new RectInt(Gym - 1, 11, 1, ArchWidth));
            foreach (int x in new[] { 1, 3, 5, 7, 29, 31, 33 }) {
                Hang(plan, WallItemType.WallBars, Gym + x, BackWall);
            }

            foreach (int x in new[] { 11, 24 }) {
                Hang(plan, WallItemType.BasketballHoop, Gym + x, BackWall);
            }

            Hang(plan, WallItemType.Clock, Gym + 19, BackWall);
            foreach (int x in new[] { 15, 20 }) {
                Put(plan, FurnitureType.GymBench, Gym + x, BackWall - 1, Side.North);
            }
        }
    }
}
