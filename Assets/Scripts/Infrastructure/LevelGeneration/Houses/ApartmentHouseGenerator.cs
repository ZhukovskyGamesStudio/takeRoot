using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    // Пятиэтажка из одинаковых секций. В каждой подъезд с лестницей в два марша, а по сторонам от неё тамбуры на две квартиры:
    // однокомнатная смотрит на нас, со второго этажа у неё балкон, двухкомнатная — во двор. Стены на всех этажах одни и те же, мебель у каждого своя
    public class ApartmentHouseGenerator {
        public const int SectionWidth = 50, Depth = 29;
        private const int DoorWidth = 2, ArchWidth = 3;
        private const int MaxAttempts = 400;
        // Рисунки балконов стоят в конфиге по порядку, застеклённый последний
        private const int BalconyViews = 5;
        private const float NurseryChance = 0.35f, ConditionersChance = 0.5f;

        // Марши стоят друг за другом: с одного этажа поднимаются по дальнему, со следующего — по ближнему
        private static readonly RectInt FarFlight = new(22, 8, StairsPlan.Width, StairsPlan.Depth);
        private static readonly RectInt NearFlight = new(22, 5, StairsPlan.Width, StairsPlan.Depth);

        private readonly Random _random;
        private readonly HouseFurnisher _furnisher;

        public ApartmentHouseGenerator(Random random) {
            _random = random;
            _furnisher = new HouseFurnisher(random);
        }

        public static int GetWidth(int sections) => sections * SectionWidth + 1;

        // План первого этажа, остальные в его Upper
        public HousePlan Generate(int sections, int storeys) {
            HousePlan above = null;
            for (int storey = storeys - 1; storey >= 0; storey--) {
                HousePlan plan = GenerateStorey(sections, storey, storey == storeys - 1);
                MakeBalconiesDiffer(plan, above);
                plan.Upper = above;
                above = plan;
            }

            return above;
        }

        // Два одинаковых балкона друг над другом выглядят копией
        private void MakeBalconiesDiffer(HousePlan plan, HousePlan above) {
            foreach (BalconyPlan balcony in plan.Balconies) {
                if (above != null && above.Balconies.Any(b => b.Position == balcony.Position && b.View == balcony.View)) {
                    balcony.View = (balcony.View + _random.Range(1, BalconyViews - 1)) % BalconyViews;
                }
            }
        }

        private HousePlan GenerateStorey(int sections, int storey, bool isLast) {
            HousePlan plan = new() { Size = new Vector2Int(GetWidth(sections), Depth), Scheme = HouseScheme.Apartments };
            for (int section = 0; section < sections; section++) {
                int x = section * SectionWidth;
                foreach (bool isMirrored in new[] { false, true }) {
                    int flat = (storey * sections + section) * 4 + (isMirrored ? 2 : 0) + 1;
                    AddFlat(plan, () => CreateOneRoomFlat(new Frame(x, isMirrored), storey > 0), flat);
                    AddFlat(plan, () => CreateTwoRoomFlat(new Frame(x, isMirrored)), flat + 1);
                    AddTambour(plan, new Frame(x, isMirrored));
                }

                AddStairwell(plan, x, storey, isLast);
            }

            plan.BuildWalls();
            new WindowPlacer(plan).PlaceAll();
            new CurtainsPlacer(_random).HangAll(plan);
            new WallItemsPlacer(plan, _random).HangAll(ConditionersChance);
            return plan;
        }

        private void AddFlat(HousePlan plan, System.Func<HousePlan> create, int number) {
            for (int i = 0; i < MaxAttempts; i++) {
                HousePlan flat = create();
                flat.Surroundings = new RectInt(Vector2Int.zero, plan.Size);
                flat.BuildWalls();
                if (!_furnisher.TryFurnish(flat)) {
                    continue;
                }

                foreach (RoomPlan room in flat.Rooms) {
                    room.Flat = number;
                    plan.Rooms.Add(room);
                }

                foreach (PassagePlan passage in flat.Passages) {
                    // На улицу ведёт только дверь подъезда
                    passage.IsEntrance = false;
                    plan.Passages.Add(passage);
                }

                plan.Furniture.AddRange(flat.Furniture);
                plan.Balconies.AddRange(flat.Balconies);
                return;
            }

            throw new System.InvalidOperationException($"No furnished flat {number}");
        }

        // Комната, кухня с входом из неё, прихожая и совмещённый санузел
        private HousePlan CreateOneRoomFlat(Frame frame, bool hasBalcony) {
            HousePlan flat = new();
            frame.AddRoom(flat, RoomType.LivingRoom, 1, 1, 8, 10);
            frame.AddRoom(flat, RoomType.Kitchen, 10, 1, 9, 5);
            frame.AddRoom(flat, RoomType.Hall, 10, 7, 9, 4);
            frame.AddRoom(flat, RoomType.Bathroom, 10, 12, 6, 4);
            frame.AddPassage(flat, 9, 8, 1, ArchWidth);
            frame.AddPassage(flat, 9, 2, 1, ArchWidth);
            frame.AddPassage(flat, 11 + _random.Range(0, 1), 11, DoorWidth, 1);
            frame.AddPassage(flat, 17, 11, DoorWidth, 1, true);
            if (hasBalcony) {
                PassagePlan door = frame.AddPassage(flat, 2, 0, DoorWidth, 1);
                door.HasDoor = false;
                door.IsToBalcony = true;
                frame.AddBalcony(flat, 2, _random.Range(0, BalconyViews - 1));
            }

            return flat;
        }

        // Коридор вдоль всей квартиры, из него все комнаты, окна во двор
        private HousePlan CreateTwoRoomFlat(Frame frame) {
            HousePlan flat = new();
            frame.AddRoom(flat, RoomType.Hall, 1, 17, 24, 3);
            frame.AddRoom(flat, RoomType.Bathroom, 1, 12, 8, 4);
            frame.AddRoom(flat, RoomType.Kitchen, 1, 21, 8, 7);
            frame.AddRoom(flat, RoomType.LivingRoom, 10, 21, 7, 7);
            frame.AddRoom(flat, _random.Chance(NurseryChance) ? RoomType.Study : RoomType.Bedroom, 18, 21, 7, 7);
            frame.AddPassage(flat, _random.Range(2, 4), 16, DoorWidth, 1);
            frame.AddPassage(flat, _random.Range(2, 6), 20, DoorWidth, 1);
            frame.AddPassage(flat, _random.Chance(0.5f) ? 10 : 15, 20, DoorWidth, 1);
            frame.AddPassage(flat, _random.Chance(0.5f) ? 18 : 23, 20, DoorWidth, 1);
            frame.AddPassage(flat, 21, 16, DoorWidth, 1, true);
            return flat;
        }

        private static void AddTambour(HousePlan plan, Frame frame) {
            frame.AddRoom(plan, RoomType.Tambour, 17, 12, 8, 4);
            frame.AddPassage(plan, 20, 11, DoorWidth, 1);
        }

        private static void AddStairwell(HousePlan plan, int x, int storey, bool isLast) {
            Frame frame = new(x, false);
            frame.AddRoom(plan, RoomType.Stairwell, 20, 1, 11, 10);
            if (storey == 0) {
                PassagePlan entrance = frame.AddPassage(plan, 24, 0, DoorWidth, 1);
                entrance.IsEntrance = true;
            }

            if (!isLast) {
                plan.Stairs.Add(CreateFlight(x, storey));
            }

            if (storey > 0) {
                plan.StairsBelow.Add(CreateFlight(x, storey - 1));
            }
        }

        private static StairsPlan CreateFlight(int x, int storey) {
            bool isFar = storey % 2 == 0;
            RectInt area = isFar ? FarFlight : NearFlight;
            area.x += x;
            return new StairsPlan { Area = area, IsRisingRight = isFar };
        }

        // Секция симметрична: правая половина — отражение левой
        private readonly struct Frame {
            private readonly int _x;
            private readonly bool _isMirrored;

            public Frame(int x, bool isMirrored) {
                _x = x;
                _isMirrored = isMirrored;
            }

            public void AddRoom(HousePlan plan, RoomType type, int x, int y, int width, int height) {
                plan.Rooms.Add(new RoomPlan(type, new[] { Reflect(new RectInt(x, y, width, height)) }));
            }

            public PassagePlan AddPassage(HousePlan plan, int x, int y, int width, int height, bool isEntrance = false) {
                PassagePlan passage = new() { Area = Reflect(new RectInt(x, y, width, height)), HasDoor = height == 1, IsEntrance = isEntrance };
                plan.Passages.Add(passage);
                return passage;
            }

            public void AddBalcony(HousePlan plan, int x, int view) {
                plan.Balconies.Add(new BalconyPlan { Position = Reflect(new RectInt(x, 0, BalconyPlan.Width, 1)).position, IsDoorOnRight = _isMirrored, View = view });
            }

            private RectInt Reflect(RectInt area) => new(_x + (_isMirrored ? SectionWidth + 1 - area.xMax : area.x), area.y, area.width, area.height);
        }
    }
}
