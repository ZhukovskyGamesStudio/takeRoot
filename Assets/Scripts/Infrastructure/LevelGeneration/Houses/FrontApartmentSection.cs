using System.Collections.Generic;
using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    // Дом длинной стороной к нам, подъезды в передней стене. Лестница у левой стены клетки, за ней тамбуры на две квартиры:
    // однокомнатная смотрит на нас, двухкомнатная — во двор. Со второго этажа у квартир на улицу балконы.
    // Если подъезды с дальней стороны, вся планировка отражена, только лестница так и стоит у дальней стены
    public class FrontApartmentSection : ApartmentSection {
        // Рисунки балконов стоят в конфиге по порядку, застеклённый последний
        public const int BalconyViews = 5;

        private const float PantryChance = 0.35f, SeparateChance = 0.9f;
        private const int PantryWidth = 4;

        // Передняя стена шахты с дверями лифта
        public const int LiftWall = 6;

        private readonly bool _hasLift, _isFromBehind, _isShopOpposite;
        private readonly HashSet<int> _shops;

        // isShopOpposite — магазины с другой стороны, чем подъезды
        public FrontApartmentSection(Random random, bool hasLift, HashSet<int> shops, bool isFromBehind, bool isShopOpposite) : base(random) {
            _hasLift = hasLift;
            _isFromBehind = isFromBehind;
            _isShopOpposite = isShopOpposite;
            _shops = shops;
        }

        public override Vector2Int GetSize(int sections) => new(GetLength(sections), Depth);

        public override System.Func<Household, HousePlan>[] GetFlats(int section, int storey) {
            Frame left = GetFrame(section, false), right = GetFrame(section, true);
            return new System.Func<Household, HousePlan>[] { _ => CreateFrontFlat(left, section * 2, storey), h => CreateBackFlat(left, section * 2, storey, h), _ => CreateFrontFlat(right, section * 2 + 1, storey), h => CreateBackFlat(right, section * 2 + 1, storey, h) };
        }

        public override void AddCommon(HousePlan plan, int section, int storey, bool isLast) {
            Frame left = GetFrame(section, false), right = GetFrame(section, true);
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
                // Площадка лестницы занимает дальнюю стену, дверь рядом с ней
                AddFrontDoor(plan, left.At(_isFromBehind ? 27 : 24, 0, DoorWidth, 1));
            }

            AddStairs(plan, GetStairsArea(section), false, storey, isLast);
        }

        protected override RectInt GetStairsArea(int section) => _isFromBehind ? new RectInt(section * Length + 20, Depth - 1 - StairsPlan.DoubleDepth, StairsPlan.NarrowWidth, StairsPlan.DoubleDepth) : GetStairs(section);

        private Frame GetFrame(int section, bool isMirrored) => new(section * Length, isMirrored, _isFromBehind);

        public static RectInt GetStairs(int section) => new(section * Length + 20, 11 - StairsPlan.DoubleDepth, StairsPlan.NarrowWidth, StairsPlan.DoubleDepth);

        private HousePlan CreateFrontFlat(Frame frame, int number, int storey) => IsShop(number, storey) && !_isShopOpposite ? CreateShop(frame) : CreateOneRoomFlat(frame, storey > 0 && !_isFromBehind);

        private HousePlan CreateBackFlat(Frame frame, int number, int storey, Household household) => IsShop(number, storey) && _isShopOpposite ? CreateBigShop(frame) : CreateTwoRoomFlat(frame, household, storey > 0 && _isFromBehind);

        private bool IsShop(int number, int storey) => storey == 0 && _shops.Contains(number);

        // На месте однокомнатной квартиры зал с дверью на улицу, а вместо санузла склад
        private HousePlan CreateShop(Frame frame) {
            HousePlan shop = new() { Scheme = HouseScheme.Shop };
            AddRoom(shop, RoomType.Shop, frame.At(1, 1, 18, 10));
            AddRoom(shop, RoomType.Storeroom, frame.At(10, 12, 6, 4));
            AddPassage(shop, frame.At(11 + Random.Range(0, 2), 11, DoorWidth, 1));
            AddFrontDoor(shop, frame.At(9, 0, DoorWidth, 1), FurnitureType.ShopDoor);
            return shop;
        }

        // На месте двухкомнатной: зал во всю её ширину, коридор и санузлы стали складом
        private HousePlan CreateBigShop(Frame frame) {
            HousePlan shop = new() { Scheme = HouseScheme.Shop };
            AddRoom(shop, RoomType.Shop, frame.At(1, 21, 24, 7));
            AddRoom(shop, RoomType.Storeroom, frame.At(1, 17, 24, 3), frame.At(1, 12, 8, 5));
            AddPassage(shop, frame.At(Random.Range(2, 6), 20, DoorWidth, 1));
            AddPassage(shop, frame.At(Random.Range(18, 22), 20, DoorWidth, 1));
            AddFrontDoor(shop, frame.At(12, Depth - 1, DoorWidth, 1), FurnitureType.ShopDoor);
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
            // Плита и мойка стоят у задней стены, поэтому проём в кухню всегда у передней
            AddPassage(flat, frame.At(9, _isFromBehind ? 3 : 2, 1, ArchWidth));
            AddPassage(flat, frame.At(11 + Random.Range(0, 1), 11, DoorWidth, 1));
            AddPassage(flat, frame.At(17, 11, DoorWidth, 1), true);
            if (hasBalcony) {
                AddBalcony(flat, frame, 2, 0);
            }

            return flat;
        }

        private void AddBalcony(HousePlan flat, Frame frame, int x, int y) {
            PassagePlan door = AddPassage(flat, frame.At(x, y, DoorWidth, 1));
            door.HasDoor = false;
            door.IsToBalcony = true;
            flat.Balconies.Add(new BalconyPlan { Position = frame.At(x, y, BalconyPlan.Width, 1).position, IsDoorOnRight = frame.IsMirrored, View = Random.Range(0, BalconyViews - 1) });
        }

        // Коридор вдоль комнат, из него все двери, окна во двор. Его дальний конец обычно отгорожен под кладовку, а санузел чаще раздельный
        private HousePlan CreateTwoRoomFlat(Frame frame, Household household, bool hasBalcony) {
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
            if (_isFromBehind) {
                // Дальняя стена кухни занята плитой и мойкой, поэтому вход из комнаты, как в однокомнатной
                AddPassage(flat, frame.At(9, 24, 1, ArchWidth));
            } else {
                AddPassage(flat, frame.At(hasPantry ? Random.Range(PantryWidth + 2, 7) : Random.Range(2, 6), 20, DoorWidth, 1));
            }

            AddPassage(flat, frame.At(Random.Chance(0.5f) ? 10 : 15, 20, DoorWidth, 1));
            AddPassage(flat, frame.At(Random.Chance(0.5f) ? 18 : 23, 20, DoorWidth, 1));
            AddPassage(flat, frame.At(_hasLift ? 20 : 21, 16, DoorWidth, 1), true);
            if (hasBalcony) {
                AddBalcony(flat, frame, 10, Depth - 1);
            }

            return flat;
        }

        // Секция симметрична: правая половина — отражение левой
        private readonly struct Frame {
            private readonly int _x;
            private readonly bool _isFromBehind;
            public readonly bool IsMirrored;

            public Frame(int x, bool isMirrored, bool isFromBehind) {
                _x = x;
                _isFromBehind = isFromBehind;
                IsMirrored = isMirrored;
            }

            public RectInt At(int x, int y, int width, int height) => new(_x + (IsMirrored ? Length + 1 - x - width : x), _isFromBehind ? Depth - y - height : y, width, height);
        }
    }
}
