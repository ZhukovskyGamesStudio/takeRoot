using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    // Дом торцом к нам, подъезды в длинной стене, их двери видны ребром.
    // Комнаты и кухни стоят вдоль длинных стен, санузлы и коридоры в середине. Дальняя половина секции — отражение ближней
    public class EndOnApartmentSection : ApartmentSection {
        // Столько клеток у стены с подъездами занимают крыльца, козырьки и лавочки
        public const int PorchStrip = 6;

        // Лестница в дальнем углу клетки, у стены с подъездами
        public const int StairsY = 31 - StairsPlan.DoubleDepth;

        private const float SeparateChance = 0.65f;

        // Раздельные санузлы во всём доме или нигде: для них соседняя однокомнатная отдаёт половину своей ванной
        private readonly bool _isOnRight, _hasShop, _isSeparate, _isShopInEnd;

        // isShopInEnd — магазин смотрит с торца на нас, иначе из длинной стены напротив подъездов
        public EndOnApartmentSection(Random random, bool isOnRight, bool hasShop, bool isShopInEnd) : base(random) {
            _isOnRight = isOnRight;
            _hasShop = hasShop;
            _isShopInEnd = isShopInEnd;
            // Под ванной у торца в магазине нет ни одной внутренней стены: стояк встал бы в витрине
            _isSeparate = random.Chance(SeparateChance) && !hasShop;
        }

        public override Vector2Int GetSize(int sections) => new(Depth, GetLength(sections));

        public override System.Func<Household, HousePlan>[] GetFlats(int section, int storey) {
            Frame near = new(section * Length, _isOnRight, false), far = new(section * Length, _isOnRight, true);
            if (IsShop(section, storey) && !_isShopInEnd) {
                return new System.Func<Household, HousePlan>[] { _ => CreateFlatByEntrance(near), _ => CreateShopBehind(near), _ => CreateFlatByEntrance(far), h => CreateFlatBehind(far, h) };
            }

            if (IsShop(section, storey)) {
                return new System.Func<Household, HousePlan>[] { _ => CreateShop(near), _ => CreateFlatByEntrance(far), h => CreateFlatBehind(far, h) };
            }

            return new System.Func<Household, HousePlan>[] { _ => CreateFlatByEntrance(near), h => CreateFlatBehind(near, h), _ => CreateFlatByEntrance(far), h => CreateFlatBehind(far, h) };
        }

        public override void AddCommon(HousePlan plan, int section, int storey, bool isLast) {
            Frame near = new(section * Length, _isOnRight, false), far = new(section * Length, _isOnRight, true);
            foreach (Frame frame in IsShop(section, storey) && _isShopInEnd ? new[] { far } : new[] { near, far }) {
                AddRoom(plan, RoomType.Tambour, frame.At(10, 15, 6, 4));
                AddPassage(plan, frame.At(10, 19, DoorWidth, 1));
            }

            AddRoom(plan, RoomType.Stairwell, near.At(1, 20, 11, 11));
            AddStairs(plan, GetStairsArea(section), _isOnRight, storey, isLast);
            if (storey > 0) {
                return;
            }

            AddSideDoor(plan, near.At(0, 21, 1, DoorWidth), FurnitureType.SideEntranceDoor, _isOnRight ? Side.East : Side.West);
        }

        protected override RectInt GetStairsArea(int section) => new Frame(section * Length, _isOnRight, false).At(1, StairsY, StairsPlan.NarrowWidth, StairsPlan.DoubleDepth);

        private bool IsShop(int section, int storey) => _hasShop && section == 0 && storey == 0;

        // Вместо обеих ближних квартир: зал во всю ширину торца, за ним склад и комнаты персонала
        private HousePlan CreateShop(Frame frame) {
            HousePlan shop = new() { Scheme = HouseScheme.Shop };
            RectInt hall = frame.At(1, 1, 27, 9);
            AddRoom(shop, RoomType.Shop, hall);
            AddRoom(shop, RoomType.Storeroom, frame.At(1, 11, 15, 8));
            AddRoom(shop, RoomType.StaffRoom, frame.At(17, 11, 11, 8));
            AddRoom(shop, RoomType.Study, frame.At(13, 20, 15, 5));
            AddPassage(shop, frame.At(Random.Range(5, 10), 10, DoorWidth, 1));
            AddPassage(shop, frame.At(Random.Range(19, 24), 10, DoorWidth, 1));
            AddPassage(shop, frame.At(Random.Range(18, 25), 19, DoorWidth, 1));
            AddFrontDoor(shop, new RectInt(hall.xMin + hall.width / 2, 0, DoorWidth, 1), FurnitureType.ShopDoor);
            return shop;
        }

        // На месте двухкомнатной: зал вдоль стены напротив подъездов, коридор стал складом, ванная — комнатой персонала
        private HousePlan CreateShopBehind(Frame frame) {
            HousePlan shop = new() { Scheme = HouseScheme.Shop };
            AddRoom(shop, RoomType.Shop, frame.At(20, 1, 8, 24));
            AddRoom(shop, RoomType.Storeroom, frame.At(13, 20, 6, 5), frame.At(17, 12, 2, 8));
            AddRoom(shop, RoomType.StaffRoom, frame.At(13, 6, 6, 5));
            AddPassage(shop, frame.At(17, 11, DoorWidth, 1));
            AddPassage(shop, frame.At(19, 20, 1, ArchWidth));
            AddSideDoor(shop, frame.At(Depth - 1, 7, 1, DoorWidth), FurnitureType.SideShopDoor, _isOnRight ? Side.West : Side.East);
            return shop;
        }

        // Однокомнатная у той же стены, что и подъезд
        private HousePlan CreateFlatByEntrance(Frame frame) {
            HousePlan flat = new();
            // Плита и мойка стоят у задней стены, поэтому проём в кухню всегда у передней
            AddRoom(flat, frame.IsFar ? RoomType.Kitchen : RoomType.LivingRoom, frame.At(1, 1, 8, 9));
            AddRoom(flat, frame.IsFar ? RoomType.LivingRoom : RoomType.Kitchen, frame.At(1, 11, 8, 8));
            AddRoom(flat, RoomType.Hall, frame.At(10, 6, 2, 6), frame.At(10, 12, 6, 2));
            AddRoom(flat, RoomType.Bathroom, frame.At(10, 1, _isSeparate ? 4 : 9, 4));
            AddPassage(flat, frame.At(9, 7, 1, ArchWidth));
            AddPassage(flat, frame.At(9, 11, 1, ArchWidth));
            AddPassage(flat, frame.At(10, 5, DoorWidth, 1));
            AddPassage(flat, frame.At(12, 14, DoorWidth, 1), true);
            return flat;
        }

        // Двухкомнатная с проходной комнатой у дальней от подъезда стены
        private HousePlan CreateFlatBehind(Frame frame, Household household) {
            HousePlan flat = new();
            if (_isSeparate) {
                // Коридор доходит до поперечного прохода: с одной его стороны туалет, с другой ванная
                AddRoom(flat, RoomType.Hall, frame.At(13, 20, 6, 5), frame.At(17, 8, 2, 12), frame.At(13, 6, 6, 2));
                AddRoom(flat, RoomType.Toilet, frame.At(13, 9, 3, 2));
                AddRoom(flat, RoomType.Bathroom, frame.At(15, 1, 4, 4));
                AddPassage(flat, frame.At(13 + Random.Range(0, 1), 8, DoorWidth, 1));
                AddPassage(flat, frame.At(15 + Random.Range(0, 2), 5, DoorWidth, 1));
            } else {
                AddRoom(flat, RoomType.Hall, frame.At(13, 20, 6, 5), frame.At(17, 12, 2, 8));
                AddRoom(flat, RoomType.Bathroom, frame.At(13, 6, 6, 5));
                AddPassage(flat, frame.At(17, 11, DoorWidth, 1));
            }

            AddRoom(flat, RoomType.Kitchen, frame.At(20, 18, 8, 7));
            AddRoom(flat, RoomType.LivingRoom, frame.At(20, 10, 8, 7));
            AddRoom(flat, PickSecondRoom(household), frame.At(20, 1, 8, 8));
            AddPassage(flat, frame.At(19, 20, 1, ArchWidth));
            AddPassage(flat, frame.At(19, 12, 1, ArchWidth));
            AddPassage(flat, frame.At(20 + Random.Range(0, 6), 9, DoorWidth, 1));
            AddPassage(flat, frame.At(13, 19, DoorWidth, 1), true);
            return flat;
        }

        private readonly struct Frame {
            private readonly int _y;
            private readonly bool _isOnRight;
            public readonly bool IsFar;

            public Frame(int y, bool isOnRight, bool isFar) {
                _y = y;
                _isOnRight = isOnRight;
                IsFar = isFar;
            }

            // x считается от длинной стены с подъездами внутрь дома
            public RectInt At(int x, int y, int width, int height) => new(_isOnRight ? Depth - x - width : x, _y + (IsFar ? Length + 1 - y - height : y), width, height);
        }
    }
}
