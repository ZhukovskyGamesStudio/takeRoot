using System.Collections.Generic;
using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    // Дом длинной стороной к нам, подъезды в передней стене. Лестница у левой стены клетки, за ней тамбуры на две квартиры:
    // однокомнатная смотрит на нас, со второго этажа у неё балкон, двухкомнатная — во двор
    public class FrontApartmentSection : ApartmentSection {
        // Рисунки балконов стоят в конфиге по порядку, застеклённый последний
        public const int BalconyViews = 5;

        private const float PantryChance = 0.35f, SeparateChance = 0.9f;
        private const int PantryWidth = 4;

        // Передняя стена шахты с дверями лифта
        public const int LiftWall = 6;

        private readonly bool _hasLift;
        private readonly HashSet<int> _shops;

        public FrontApartmentSection(Random random, bool hasLift, HashSet<int> shops) : base(random) {
            _hasLift = hasLift;
            _shops = shops;
        }

        public override Vector2Int GetSize(int sections) => new(GetLength(sections), Depth);

        public override System.Func<Household, HousePlan>[] GetFlats(int section, int storey) {
            Frame left = new(section * Length, false), right = new(section * Length, true);
            return new System.Func<Household, HousePlan>[] { _ => CreateFrontFlat(left, section * 2, storey), h => CreateTwoRoomFlat(left, h), _ => CreateFrontFlat(right, section * 2 + 1, storey), h => CreateTwoRoomFlat(right, h) };
        }

        public override void AddCommon(HousePlan plan, int section, int storey, bool isLast) {
            Frame left = new(section * Length, false), right = new(section * Length, true);
            if (_hasLift) {
                // Справа от лестницы шахта, между ними проём в общий на четыре квартиры холл
                AddRoom(plan, RoomType.Stairwell, left.At(20, 1, 7, 10), left.At(27, 1, 4, LiftWall - 1));
                AddRoom(plan, RoomType.LiftShaft, left.At(28, LiftWall + 1, 3, 10 - LiftWall));
                plan.WallItems.Add(new WallItemPlan { Type = WallItemType.LiftDoors, Position = left.At(28, LiftWall, 1, 1).position });
                AddRoom(plan, RoomType.Tambour, left.At(17, 12, 17, 4));
                AddPassage(plan, left.At(25, 11, DoorWidth, 1)).HasDoor = false;
            } else {
                // Двери обоих тамбуров рядом, справа от лестницы
                AddRoom(plan, RoomType.Stairwell, left.At(20, 1, 11, 10));
                AddRoom(plan, RoomType.Tambour, left.At(17, 12, 10, 4));
                AddPassage(plan, left.At(25, 11, DoorWidth, 1));
                AddRoom(plan, RoomType.Tambour, right.At(17, 12, 6, 4));
                AddPassage(plan, right.At(20, 11, DoorWidth, 1));
            }

            if (storey == 0) {
                AddPassage(plan, left.At(24, 0, DoorWidth, 1), true);
            }

            AddStairs(plan, GetStairs(section), false, storey, isLast);
        }

        protected override RectInt GetStairsArea(int section) => GetStairs(section);

        public static RectInt GetStairs(int section) => new(section * Length + 20, 11 - StairsPlan.DoubleDepth, StairsPlan.NarrowWidth, StairsPlan.DoubleDepth);

        private HousePlan CreateFrontFlat(Frame frame, int number, int storey) => storey == 0 && _shops.Contains(number) ? CreateShop(frame) : CreateOneRoomFlat(frame, storey > 0);

        // На месте однокомнатной квартиры зал с дверью на улицу, а вместо санузла склад
        private HousePlan CreateShop(Frame frame) {
            HousePlan shop = new() { Scheme = HouseScheme.Shop };
            AddRoom(shop, RoomType.Shop, frame.At(1, 1, 18, 10));
            AddRoom(shop, RoomType.Storeroom, frame.At(10, 12, 6, 4));
            AddPassage(shop, frame.At(11 + Random.Range(0, 2), 11, DoorWidth, 1));
            AddShopDoor(shop, frame.At(9, 0, DoorWidth, 1).xMin);
            return shop;
        }

        // Комната, кухня с входом из неё, прихожая и совмещённый санузел
        private HousePlan CreateOneRoomFlat(Frame frame, bool hasBalcony) {
            HousePlan flat = new();
            AddRoom(flat, RoomType.LivingRoom, frame.At(1, 1, 8, 10));
            AddRoom(flat, RoomType.Kitchen, frame.At(10, 1, 9, 5));
            AddRoom(flat, RoomType.Hall, frame.At(10, 7, 9, 4));
            AddRoom(flat, RoomType.Bathroom, frame.At(10, 12, 6, 4));
            AddPassage(flat, frame.At(9, 8, 1, ArchWidth));
            AddPassage(flat, frame.At(9, 2, 1, ArchWidth));
            AddPassage(flat, frame.At(11 + Random.Range(0, 1), 11, DoorWidth, 1));
            AddPassage(flat, frame.At(17, 11, DoorWidth, 1), true);
            if (hasBalcony) {
                PassagePlan door = AddPassage(flat, frame.At(2, 0, DoorWidth, 1));
                door.HasDoor = false;
                door.IsToBalcony = true;
                flat.Balconies.Add(new BalconyPlan { Position = frame.At(2, 0, BalconyPlan.Width, 1).position, IsDoorOnRight = frame.IsMirrored, View = Random.Range(0, BalconyViews - 1) });
            }

            return flat;
        }

        // Коридор вдоль комнат, из него все двери, окна во двор. Его дальний конец обычно отгорожен под кладовку, а санузел чаще раздельный
        private HousePlan CreateTwoRoomFlat(Frame frame, Household household) {
            HousePlan flat = new();
            bool hasPantry = Random.Chance(PantryChance), isSeparate = !hasPantry && Random.Chance(household == Household.Couple ? 0.5f : SeparateChance);
            if (hasPantry) {
                AddRoom(flat, RoomType.Pantry, frame.At(1, 17, PantryWidth, 3));
                AddRoom(flat, RoomType.Hall, frame.At(PantryWidth + 2, 17, 23 - PantryWidth, 3));
                AddPassage(flat, frame.At(PantryWidth + 1, 17, 1, 2));
            } else {
                AddRoom(flat, RoomType.Hall, frame.At(1, 17, 24, 3));
            }

            if (isSeparate) {
                AddRoom(flat, RoomType.Toilet, frame.At(1, 12, 3, 4));
                AddRoom(flat, RoomType.Bathroom, frame.At(5, 12, 4, 4));
                AddPassage(flat, frame.At(Random.Range(1, 2), 16, DoorWidth, 1));
                AddPassage(flat, frame.At(Random.Range(5, 7), 16, DoorWidth, 1));
            } else {
                AddRoom(flat, RoomType.Bathroom, frame.At(1, 12, 8, 4));
                AddPassage(flat, frame.At(hasPantry ? Random.Range(PantryWidth + 2, 7) : Random.Range(2, 4), 16, DoorWidth, 1));
            }

            AddRoom(flat, RoomType.Kitchen, frame.At(1, 21, 8, 7));
            AddRoom(flat, RoomType.LivingRoom, frame.At(10, 21, 7, 7));
            AddRoom(flat, PickSecondRoom(household), frame.At(18, 21, 7, 7));
            AddPassage(flat, frame.At(hasPantry ? Random.Range(PantryWidth + 2, 7) : Random.Range(2, 6), 20, DoorWidth, 1));
            AddPassage(flat, frame.At(Random.Chance(0.5f) ? 10 : 15, 20, DoorWidth, 1));
            AddPassage(flat, frame.At(Random.Chance(0.5f) ? 18 : 23, 20, DoorWidth, 1));
            AddPassage(flat, frame.At(_hasLift ? 20 : 21, 16, DoorWidth, 1), true);
            return flat;
        }

        // Секция симметрична: правая половина — отражение левой
        private readonly struct Frame {
            private readonly int _x;
            public readonly bool IsMirrored;

            public Frame(int x, bool isMirrored) {
                _x = x;
                IsMirrored = isMirrored;
            }

            public RectInt At(int x, int y, int width, int height) => new(_x + (IsMirrored ? Length + 1 - x - width : x), y, width, height);
        }
    }
}
