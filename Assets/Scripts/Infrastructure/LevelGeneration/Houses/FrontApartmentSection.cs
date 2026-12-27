using System.Collections.Generic;
using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    // Дом длинной стороной к нам, подъезды в передней стене. По сторонам от лестницы тамбуры на две квартиры:
    // однокомнатная смотрит на нас, со второго этажа у неё балкон, двухкомнатная — во двор
    public class FrontApartmentSection : ApartmentSection {
        // Рисунки балконов стоят в конфиге по порядку, застеклённый последний
        public const int BalconyViews = 5;

        private readonly bool _hasLift;
        private readonly HashSet<int> _shops;

        public FrontApartmentSection(Random random, bool hasLift, HashSet<int> shops) : base(random) {
            _hasLift = hasLift;
            _shops = shops;
        }

        public override Vector2Int GetSize(int sections) => new(GetLength(sections), Depth);

        public override System.Func<HousePlan>[] GetFlats(int section, int storey) {
            Frame left = new(section * Length, false), right = new(section * Length, true);
            return new System.Func<HousePlan>[] { () => CreateFrontFlat(left, section * 2, storey), () => CreateTwoRoomFlat(left), () => CreateFrontFlat(right, section * 2 + 1, storey), () => CreateTwoRoomFlat(right) };
        }

        public override void AddCommon(HousePlan plan, int section, int storey, bool isLast) {
            Frame left = new(section * Length, false), right = new(section * Length, true);
            foreach (Frame frame in new[] { left, right }) {
                AddRoom(plan, RoomType.Tambour, frame.At(17, 12, _hasLift ? 5 : 8, 4));
                AddPassage(plan, frame.At(20, 11, DoorWidth, 1));
            }

            AddRoom(plan, RoomType.Stairwell, left.At(20, 1, 11, 10));
            if (storey == 0) {
                AddPassage(plan, left.At(24, 0, DoorWidth, 1), true);
            }

            // Перед лифтом нужна площадка, поэтому марши ближе к входу
            AddFlights(plan, new Vector2Int(section * Length + 22, _hasLift ? 3 : 5), storey, isLast);
            if (_hasLift) {
                AddRoom(plan, RoomType.LiftShaft, left.At(23, 12, 5, 4));
                plan.WallItems.Add(new WallItemPlan { Type = WallItemType.LiftDoors, Position = left.At(23, 11, 1, 1).position });
            }
        }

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

        // Коридор вдоль всей квартиры, из него все комнаты, окна во двор
        private HousePlan CreateTwoRoomFlat(Frame frame) {
            HousePlan flat = new();
            AddRoom(flat, RoomType.Hall, frame.At(1, 17, 24, 3));
            AddRoom(flat, RoomType.Bathroom, frame.At(1, 12, 8, 4));
            AddRoom(flat, RoomType.Kitchen, frame.At(1, 21, 8, 7));
            AddRoom(flat, RoomType.LivingRoom, frame.At(10, 21, 7, 7));
            AddRoom(flat, PickSecondRoom(), frame.At(18, 21, 7, 7));
            AddPassage(flat, frame.At(Random.Range(2, 4), 16, DoorWidth, 1));
            AddPassage(flat, frame.At(Random.Range(2, 6), 20, DoorWidth, 1));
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
