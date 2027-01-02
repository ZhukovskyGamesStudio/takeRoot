using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    // Двух-трёхэтажный дом длинной стороной к нам: на площадке две двухкомнатные квартиры насквозь, комната смотрит на нас,
    // кухня и вторая комната — во двор. Магазин занимает на первом этаже соседние квартиры двух подъездов
    public class LowRiseSection : ApartmentSection {
        public new const int Length = 34, Depth = 27;
        private const int ShopDepth = 8, RoomWidth = 10;

        private const float PantryChance = 0.4f, SeparateChance = 0.85f;
        private const int PantryWidth = 3;

        private readonly int? _shop;

        // shop — после какой секции магазин
        public LowRiseSection(Random random, int? shop) : base(random) {
            _shop = shop;
        }

        public override int SectionLength => Length;

        public new static int GetLength(int sections) => sections * Length + 1;

        public override Vector2Int GetSize(int sections) => new(GetLength(sections), Depth);

        public override System.Func<Household, HousePlan>[] GetFlats(int section, int storey) {
            Frame left = new(section * Length, false), right = new(section * Length, true);
            bool isShopOnLeft = storey == 0 && _shop == section - 1, isShopOnRight = storey == 0 && _shop == section;
            return new System.Func<Household, HousePlan>[] { h => isShopOnLeft ? CreateFlatBehindShop(left) : CreateFlat(left, h), h => isShopOnRight ? CreateShop(right, (section + 1) * Length) : CreateFlat(right, h) };
        }

        public override void AddCommon(HousePlan plan, int section, int storey, bool isLast) {
            int x = section * Length;
            AddRoom(plan, RoomType.Stairwell, new RectInt(x + 12, 1, 11, 10));
            if (storey == 0) {
                AddPassage(plan, new RectInt(x + 16, 0, DoorWidth, 1), true);
            }

            AddStairs(plan, GetStairs(section), false, storey, isLast);
        }

        protected override RectInt GetStairsArea(int section) => GetStairs(section);

        // Между дверями квартир, справа от неё остаётся место под щит
        public static RectInt GetStairs(int section) => new(section * Length + 14, 11 - StairsPlan.DoubleDepth, StairsPlan.NarrowWidth, StairsPlan.DoubleDepth);

        private HousePlan CreateFlat(Frame frame, Household household) {
            HousePlan flat = new();
            // Глухой конец коридора часто отгорожен под кладовку, а без неё туда выходит дверь туалета
            bool hasPantry = Random.Chance(PantryChance), isSeparate = !hasPantry && Random.Chance(household == Household.Couple ? 0.5f : SeparateChance);
            if (isSeparate) {
                AddRoom(flat, RoomType.Toilet, frame.At(1, 10, 3, 4));
                AddRoom(flat, RoomType.Bathroom, frame.At(5, 10, 3, 4));
                AddPassage(flat, frame.At(Random.Range(1, 2), 14, DoorWidth, 1));
                AddPassage(flat, frame.At(Random.Range(5, 6), 14, DoorWidth, 1));
            } else {
                AddRoom(flat, RoomType.Bathroom, frame.At(1, 10, 7, 4));
                AddPassage(flat, frame.At(Random.Range(GetCorridorStart(hasPantry), 6), 14, DoorWidth, 1));
            }

            // После санузла: в тесной ванной место одно, и высокий шкаф у стены перед ней его закрыл бы
            AddRoom(flat, RoomType.LivingRoom, frame.At(1, 1, RoomWidth, ShopDepth));

            RectInt[] entrance = { frame.At(9, 10, 2, 5), frame.At(11, 12, 6, 3) };
            if (hasPantry) {
                AddRoom(flat, RoomType.Pantry, frame.At(1, 15, PantryWidth, 3));
                AddPassage(flat, frame.At(PantryWidth + 1, 15, 1, 2));
                AddRoom(flat, RoomType.Hall, frame.At(PantryWidth + 2, 15, 15 - PantryWidth, 3), entrance[0], entrance[1]);
            } else {
                AddRoom(flat, RoomType.Hall, frame.At(1, 15, 16, 3), entrance[0], entrance[1]);
            }

            AddPassage(flat, frame.At(9, 9, DoorWidth, 1));
            AddBack(flat, frame, PickSecondRoom(household), hasPantry);
            return flat;
        }

        // Передняя комната отошла магазину, квартира стала однокомнатной
        private HousePlan CreateFlatBehindShop(Frame frame) {
            HousePlan flat = new();
            AddRoom(flat, RoomType.Bathroom, frame.At(1, 10, RoomWidth, 4));
            AddRoom(flat, RoomType.Hall, frame.At(1, 15, 16, 3), frame.At(12, 12, 5, 3));
            AddPassage(flat, frame.At(Random.Range(GetCorridorStart(false), 6), 14, DoorWidth, 1));
            AddBack(flat, frame, RoomType.LivingRoom, false);
            return flat;
        }

        private void AddBack(HousePlan flat, Frame frame, RoomType room, bool hasPantry) {
            AddRoom(flat, RoomType.Kitchen, frame.At(1, 19, 8, 7));
            AddRoom(flat, room, frame.At(10, 19, 7, 7));
            AddPassage(flat, frame.At(Random.Range(GetCorridorStart(hasPantry), 7), 18, DoorWidth, 1));
            AddPassage(flat, frame.At(Random.Chance(0.5f) ? 10 : 15, 18, DoorWidth, 1));
            AddPassage(flat, frame.At(12, 11, DoorWidth, 1), true);
        }

        private static int GetCorridorStart(bool hasPantry) => hasPantry ? PantryWidth + 2 : 2;

        // Зал по обе стороны стены между подъездами, склад и комнаты персонала — на месте одной из квартир
        private HousePlan CreateShop(Frame frame, int wallX) {
            HousePlan shop = new() { Scheme = HouseScheme.Shop };
            AddRoom(shop, RoomType.Shop, new RectInt(wallX - RoomWidth, 1, RoomWidth * 2 + 1, ShopDepth));
            AddRoom(shop, RoomType.Storeroom, frame.At(1, 10, RoomWidth, 8), frame.At(11, 12, 6, 6));
            AddRoom(shop, RoomType.StaffRoom, frame.At(1, 19, 8, 7));
            AddRoom(shop, RoomType.Study, frame.At(10, 19, 7, 7));
            AddPassage(shop, frame.At(Random.Range(3, 6), 9, DoorWidth, 1));
            AddPassage(shop, frame.At(Random.Range(2, 6), 18, DoorWidth, 1));
            AddPassage(shop, frame.At(Random.Chance(0.5f) ? 10 : 15, 18, DoorWidth, 1));
            AddShopDoor(shop, wallX);
            return shop;
        }

        // Правая половина секции — отражение левой
        private readonly struct Frame {
            private readonly int _x;
            private readonly bool _isMirrored;

            public Frame(int x, bool isMirrored) {
                _x = x;
                _isMirrored = isMirrored;
            }

            public RectInt At(int x, int y, int width, int height) => new(_x + (_isMirrored ? Length + 1 - x - width : x), y, width, height);
        }
    }
}
