using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    // Обставляет комнаты так, как это делают люди: сначала то, без чего комната не комната, потом остальное, если влезет
    public class HouseFurnisher {
        private static readonly FurnitureType[] SideSofas = { FurnitureType.SofaSide1, FurnitureType.SofaSide2 };
        private static readonly FurnitureType[] SideDesks = { FurnitureType.OfficeTable4, FurnitureType.OfficeTable5 };
        private static readonly FurnitureType[] FrontDesks = { FurnitureType.OfficeTable1, FurnitureType.OfficeTable2, FurnitureType.OfficeTable3 };
        private static readonly FurnitureType[] OfficeShelves = { FurnitureType.OfficeBookshelf1, FurnitureType.OfficeBookshelf2 };

        // От дивана до телевизора полтора-два с половиной метра
        private const int MinDistanceToTv = 3, MaxDistanceToTv = 5;
        private const int ShelfViews = 5, FridgeViews = 3;
        private const int TvDepth = 2, SofaDepth = 2;

        private readonly Random _random;
        private HousePlan _plan;
        private FurniturePlacer _placer;

        public HouseFurnisher(Random random) {
            _random = random;
        }

        // false — в какую-то комнату не поместилось главное, и дом нужно собрать заново
        public bool TryFurnish(HousePlan plan) {
            _plan = plan;
            _placer = new FurniturePlacer(plan, _random);
            if (!plan.Rooms.All(TryFurnishRoom)) {
                return false;
            }

            PlaceWashingMachine();
            return true;
        }

        // Стиралка стоит в ванной, а если там тесно — на кухне
        private void PlaceWashingMachine() {
            RoomType[] places = { RoomType.Bathroom, RoomType.Kitchen, RoomType.Pantry };
            FurnitureGroup machine = new FurnitureGroup().Add(FurnitureType.WashingMachine, 0, 0, Side.North).KeepClear(0, -1, 2);
            places.SelectMany(type => _plan.Rooms.Where(r => r.Type == type)).Any(room => _placer.TryPlace(room, machine));
        }

        private bool TryFurnishRoom(RoomPlan room) {
            return room.Type switch {
                RoomType.Hall => TryFurnishHall(room),
                RoomType.LivingRoom => TryFurnishLivingRoom(room),
                RoomType.Kitchen => TryFurnishKitchen(room),
                RoomType.Bedroom => TryFurnishBedroom(room),
                RoomType.Study => TryFurnishStudy(room),
                RoomType.Bathroom => TryFurnishBathroom(room),
                RoomType.Pantry => TryFurnishPantry(room),
                RoomType.Landing => TryFurnishLanding(room),
                RoomType.Garage => TryFurnishGarage(room),
                RoomType.Shed => TryFurnishShed(room),
                RoomType.Transformer => TryFurnishTransformer(room),
                RoomType.Shop => _plan.IsSupermarket ? TryFurnishSupermarket(room) : TryFurnishShop(room),
                RoomType.Storeroom => TryFurnishStoreroom(room),
                RoomType.StaffRoom => TryFurnishStaffRoom(room),
                _ => TryFurnishWorkshop(room)
            };
        }

        private bool TryFurnishHall(RoomPlan room) {
            PassagePlan entrance = _plan.Passages.First(p => p.IsEntrance && IsNear(room, p));
            Vector2 door = entrance.Area.center;
            float NearDoor(Vector2Int position) => -0.6f * Vector2.Distance(position, door);

            FurnitureGroup hanger = AtSideWall(FurnitureType.ClothesHanger);
            bool isHangerPlaced = _placer.TryPlace(room, hanger, NearDoor) || _placer.TryPlace(room, hanger.Mirror(), NearDoor);
            Chance(0.6f, room, new FurnitureGroup().Add(FurnitureType.HumanShelfes, 0, 0, Side.North).KeepClear(0, -1, 2), NearDoor);
            Chance(0.6f, room, AtSideWall(FurnitureType.Drawer), NearDoor);
            Vector2Int mat = new(entrance.Area.xMin, room.Cells.Contains(entrance.Area.position + Vector2Int.up) ? entrance.Area.y + 1 : entrance.Area.y - 3);
            Chance(0.7f, room, new FurnitureGroup().Add(FurnitureType.Carpet), p => p == mat ? 0f : float.NegativeInfinity);
            return isHangerPlaced;
        }

        private bool TryFurnishLivingRoom(RoomPlan room) {
            FurnitureGroup sofasAroundTv = new FurnitureGroup()
                .Add(FurnitureType.TvTable, 2, 5, Side.North)
                .Add(_random.Pick(SideSofas), 6, 0, Side.East)
                .Add(FurnitureType.Carpet, 3, 0)
                .KeepClear(2, 1, 4, 4);
            List<FurnitureGroup> layouts = new() { SofaAndTv(room), sofasAroundTv };
            if (_random.Chance(0.3f)) {
                layouts.Reverse();
            }

            if (!layouts.Any(l => TryPlaceAnySide(room, l))) {
                return false;
            }

            if (!Has(room, SideSofas)) {
                Chance(0.6f, room, SideSofa());
            }

            Chance(0.85f, room, AtSideWall(FurnitureType.FloorLamp), NearSofaOrBed(room));
            TryPlaceAnySide(room, new FurnitureGroup().Add(FurnitureType.Bookshelf, 0, 0, Side.North).KeepClear(0, -1, 4));
            if (room.Cells.Count >= 90) {
                Chance(0.35f, room, DiningTable(), CloseToCenter(room, 5, 3));
            }

            Chance(0.7f, room, new FurnitureGroup().Add(FurnitureType.HumanShelfes, 0, 0, Side.North).KeepClear(0, -1, 2));
            Chance(0.5f, room, AtSideWall(FurnitureType.Drawer));
            return true;
        }

        private bool TryFurnishKitchen(RoomPlan room) {
            // Плита, столешница с мойкой и холодильник в одном углу — рабочий треугольник, как в любой кухне
            FurnitureGroup line = new FurnitureGroup()
                .Add(FurnitureType.KitchenStove, 0, 3, Side.North)
                .Add(FurnitureType.Kitchen, 2, 2, Side.North)
                .Add(FurnitureType.Fridge, 7, 0, Side.East)
                .KeepClear(0, 2, 7);
            if (!TryPlaceAnySide(room, line)) {
                return false;
            }

            bool isTablePlaced = _placer.TryPlace(room, DiningTable(), CloseToCenter(room, 5, 3)) || TryPlaceAnySide(room, SmallTable());
            Chance(0.6f, room, new FurnitureGroup().Add(FurnitureType.HumanShelfes, 0, 0, Side.North).KeepClear(0, -1, 2));
            return isTablePlaced;
        }

        private bool TryFurnishBedroom(RoomPlan room) {
            // Хозяйская спальня самая большая, в ней двуспальная кровать
            bool isMain = _plan.Rooms.Where(r => r.Type == RoomType.Bedroom).OrderByDescending(r => r.Cells.Count).First() == room;
            FurnitureGroup[] beds = isMain ? new[] { DoubleBed(2), DoubleBed(1), SingleBed() } : new[] { SingleBed() };
            FurnitureGroup wardrobe = new FurnitureGroup().Add(FurnitureType.Wardrobe, 0, 0, Side.North).KeepClear(0, -1, 4);
            FurnitureGroup shelves = new FurnitureGroup().Add(FurnitureType.HumanShelfes, 0, 0, Side.North).KeepClear(0, -1, 2);
            bool isFurnished = beds.Any(bed => new[] { wardrobe, shelves }.Any(storage =>
                _placer.TryPlaceTogether(() => TryPlaceAnySide(room, bed), () => _placer.TryPlace(room, storage))));
            if (!isFurnished) {
                return false;
            }

            Chance(0.7f, room, AtSideWall(FurnitureType.FloorLamp), NearSofaOrBed(room));
            Chance(0.75f, room, SideDesk());
            Chance(0.7f, room, AtSideWall(FurnitureType.Drawer));
            Chance(0.4f, room, new FurnitureGroup().Add(FurnitureType.HumanShelfes, 0, 0, Side.North).KeepClear(0, -1, 2));
            if (!Has(room, FurnitureType.Carpet)) {
                Chance(0.7f, room, new FurnitureGroup().Add(FurnitureType.Carpet), CloseToCenter(room, 2, 3));
            }

            return true;
        }

        private bool TryFurnishStudy(RoomPlan room) {
            if (!TryPlaceAnySide(room, SideDesk()) && !TryPlaceAnySide(room, FrontDesk())) {
                return false;
            }

            foreach (FurnitureType shelf in OfficeShelves.OrderBy(_ => _random.Next())) {
                _placer.TryPlace(room, new FurnitureGroup().Add(shelf, 0, 0, Side.North).KeepClear(0, -1, 3));
            }

            Chance(0.7f, room, AtSideWall(FurnitureType.FloorLamp));
            Chance(0.6f, room, FrontDesk());
            Chance(0.5f, room, SideSofa());
            Chance(0.6f, room, new FurnitureGroup().Add(FurnitureType.HumanShelfes, 0, 0, Side.North).KeepClear(0, -1, 2));
            Chance(0.6f, room, new FurnitureGroup().Add(FurnitureType.Carpet), CloseToCenter(room, 2, 3));
            return true;
        }

        private bool TryFurnishBathroom(RoomPlan room) {
            FurnitureGroup bath = new FurnitureGroup().Add(FurnitureType.Bath, 0, 0, Side.North).KeepClear(0, -1, 3);
            FurnitureGroup shower = new FurnitureGroup().Add(FurnitureType.Shower, 0, 0, Side.North).KeepClear(0, -1, 3);
            FurnitureGroup bathByDoor = new FurnitureGroup().Add(FurnitureType.Bath, 0, 0, Side.South).KeepClear(0, 2, 3);
            bool isWashPlaced = _random.Chance(0.3f) && _placer.TryPlace(room, shower) || TryPlaceAnySide(room, bath) || TryPlaceAnySide(room, bathByDoor);
            FurnitureGroup toilet = new FurnitureGroup().Add(FurnitureType.Toilet, 0, 0, Side.West).KeepClear(2, 0);
            FurnitureGroup sink = new FurnitureGroup().Add(FurnitureType.Sink, 0, 0, Side.West).KeepClear(1, 0).KeepClear(0, 1);
            return isWashPlaced && TryPlaceAnySide(room, toilet) && TryPlaceAnySide(room, sink);
        }

        private bool TryFurnishPantry(RoomPlan room) {
            bool isShelfPlaced = _placer.TryPlace(room, new FurnitureGroup().Add(FurnitureType.HumanShelfes, 0, 0, Side.North));
            bool isCratePlaced = TryPlaceAnySide(room, new FurnitureGroup().Add(FurnitureType.HumanCrate, 0, 0, Side.West));
            if (!isShelfPlaced) {
                TryPlaceAnySide(room, new FurnitureGroup().Add(FurnitureType.HumanCrate, 0, 0, Side.West));
            }

            return isShelfPlaced || isCratePlaced;
        }

        // Холл у лестницы: уголок для чтения и место, куда складывают то, что не влезло в спальни
        private bool TryFurnishLanding(RoomPlan room) {
            TryPlaceAnySide(room, SideSofa());
            Chance(0.9f, room, AtSideWall(FurnitureType.FloorLamp), NearSofaOrBed(room));
            Chance(0.7f, room, new FurnitureGroup().Add(FurnitureType.Carpet), CloseToCenter(room, 2, 3));
            Chance(0.6f, room, AtSideWall(FurnitureType.Drawer));
            Chance(0.5f, room, SideDesk());
            return true;
        }

        // Место машины посередине свободно, вещи по краям. Кто-то гараж забил, у кого-то он почти пустой
        private bool TryFurnishGarage(RoomPlan room) {
            Chance(0.6f, room, new FurnitureGroup().Add(FurnitureType.GarageTable, 1, 0, Side.East).KeepClear(0, 0, 1, 4));
            for (int i = _random.Range(0, 2); i > 0; i--) {
                _placer.TryPlace(room, new FurnitureGroup().Add(FurnitureType.HumanShelfes, 0, 0, Side.North).KeepClear(0, -1, 2));
            }

            for (int i = _random.Range(0, 3); i > 0; i--) {
                TryPlaceAnySide(room, new FurnitureGroup().Add(FurnitureType.HumanCrate, 0, 0, Side.West));
            }

            Chance(0.3f, room, new FurnitureGroup().Add(FurnitureType.Barrel, 0, 0, Side.West));
            return true;
        }

        // Дрова, банки и всё, что жалко выбросить
        private bool TryFurnishShed(RoomPlan room) {
            Chance(0.65f, room, new FurnitureGroup().Add(FurnitureType.Woodpile, 0, 0, Side.North).KeepClear(0, -1, 3));
            Chance(0.5f, room, new FurnitureGroup().Add(FurnitureType.HumanShelfes, 0, 0, Side.North).KeepClear(0, -1, 2));
            for (int i = _random.Range(0, 2); i > 0; i--) {
                TryPlaceAnySide(room, new FurnitureGroup().Add(FurnitureType.HumanCrate, 0, 0, Side.West));
            }

            return true;
        }

        // Два шкафа у дальней стены, проход перед ними
        private bool TryFurnishTransformer(RoomPlan room) {
            FurnitureGroup cabinet = new FurnitureGroup().Add(FurnitureType.TransformerCabinet, 0, 0, Side.North).KeepClear(0, -2, 3, 2);
            return _placer.TryPlace(room, cabinet) && _placer.TryPlace(room, cabinet);
        }

        // Продавец за прилавком, товар у него за спиной. Двери в задние комнаты остаются свободны
        private bool TryFurnishShop(RoomPlan room) {
            const int counterRow = 3, passage = 3;
            RectInt area = room.Bounds;
            Queue<int> fridges = new(Repeat(Shuffled(FridgeViews)));
            AddShelvesAtBackWall(area);

            // Витрины и касса в ряд до самой стены, с другого края проход для продавца
            bool isPassageOnRight = _random.Chance(0.5f);
            int units = (area.width - passage) / FurnitureShapes.Get(FurnitureType.ShopCounter).Width, counter = _random.Range(0, units - 1);
            for (int i = 0; i < units; i++) {
                bool isCounter = i == counter;
                FurnitureType type = isCounter ? FurnitureType.ShopCounter : FurnitureType.ShopFridge;
                int width = FurnitureShapes.Get(type).Width, x = isPassageOnRight ? area.xMin + i * width : area.xMax - (i + 1) * width;
                _plan.Furniture.Add(new FurniturePlan { Type = type, Position = new Vector2Int(x, area.yMin + counterRow), View = isCounter ? 0 : fridges.Dequeue() });
            }

            return true;
        }

        // Самообслуживание: ряды полок с проходами, в ближнем ряду витрины, кассы сбоку от входа
        private bool TryFurnishSupermarket(RoomPlan room) {
            const int rowStep = 6, block = 12, aisle = 3, tillRow = 3, tillStep = 6, tills = 3;
            RectInt area = room.Bounds;
            AddShelvesAtBackWall(area);
            int count = (area.width - aisle) / (block + aisle), left = area.xMin + (area.width - count * block - (count - 1) * aisle) / 2;
            bool isTillOnLeft = _random.Chance(0.5f);
            for (int row = 1; row <= 2; row++) {
                Queue<int> shelves = new(Repeat(Shuffled(ShelfViews))), fridges = new(Repeat(Shuffled(FridgeViews)));
                for (int i = 0; i < count; i++) {
                    FurnitureType type = row == 2 && i == (isTillOnLeft ? count - 1 : 0) ? FurnitureType.ShopFridge : FurnitureType.ShopShelf;
                    int width = FurnitureShapes.Get(type).Width;
                    for (int x = 0; x < block; x += width) {
                        _plan.Furniture.Add(new FurniturePlan { Type = type, Position = new Vector2Int(left + i * (block + aisle) + x, area.yMax - 1 - row * rowStep), View = type == FurnitureType.ShopFridge ? fridges.Dequeue() : shelves.Dequeue() });
                    }
                }
            }

            for (int i = 0; i < tills; i++) {
                int x = isTillOnLeft ? area.xMin + 2 + i * tillStep : area.xMax - 2 - i * tillStep - FurnitureShapes.Get(FurnitureType.ShopCounter).Width;
                _plan.Furniture.Add(new FurniturePlan { Type = FurnitureType.ShopCounter, Position = new Vector2Int(x, area.yMin + tillRow) });
            }

            return true;
        }

        private void AddShelvesAtBackWall(RectInt area) {
            // В большом зале полки идут по второму кругу, рядом одинаковых всё равно нет
            Queue<int> shelves = new(Repeat(Shuffled(ShelfViews)));
            List<RectInt> doors = _plan.Passages.Where(p => p.Area.y == area.yMax).Select(p => p.Area).OrderBy(d => d.x).ToList();
            int[] edges = doors.SelectMany(d => new[] { d.xMin, d.xMax }).Prepend(area.xMin).Append(area.xMax).ToArray();
            List<RangeInt> gaps = Enumerable.Range(0, edges.Length / 2).Select(i => new RangeInt(edges[i * 2], edges[i * 2 + 1] - edges[i * 2])).ToList();
            int shelfWidth = FurnitureShapes.Get(FurnitureType.ShopShelf).Width;
            List<RangeInt> wide = gaps.Where(g => g.length >= shelfWidth).ToList();
            RangeInt withCooler = wide[_random.Next(wide.Count)];
            foreach (RangeInt gap in wide) {
                int count = gap.length / shelfWidth;
                // Холодильник уже полки, свободная клетка остаётся у двери
                bool isDoorOnLeft = doors.Any(d => d.xMax == gap.start), hasCooler = gap.Equals(withCooler);
                int coolerSlot = !hasCooler ? -1 : isDoorOnLeft ? 0 : count - 1;
                for (int i = 0; i < count; i++) {
                    bool isCooler = i == coolerSlot;
                    _plan.Furniture.Add(new FurniturePlan {
                        Type = isCooler ? FurnitureType.ShopCooler : FurnitureType.ShopShelf, Wall = Side.North, View = isCooler ? 0 : shelves.Dequeue(),
                        Position = new Vector2Int(gap.start + i * shelfWidth + (isCooler && isDoorOnLeft ? 1 : 0), area.yMax - 1)
                    });
                }
            }
        }

        private static IEnumerable<int> Repeat(IEnumerable<int> views) => Enumerable.Repeat(views, 6).SelectMany(v => v);

        private IEnumerable<int> Shuffled(int count) => Enumerable.Range(0, count).OrderBy(_ => _random.Next()).ToList();

        private bool TryFurnishStoreroom(RoomPlan room) {
            const int cellsPerShelf = 60, cellsPerCrate = 25;
            for (int i = _random.Range(1, 2) + room.Cells.Count / cellsPerShelf; i > 0; i--) {
                _placer.TryPlace(room, new FurnitureGroup().Add(FurnitureType.HumanShelfes, 0, 0, Side.North).KeepClear(0, -1, 2));
            }

            for (int i = _random.Range(2, 4) + room.Cells.Count / cellsPerCrate; i > 0; i--) {
                TryPlaceAnySide(room, new FurnitureGroup().Add(FurnitureType.HumanCrate, 0, 0, Side.West));
            }

            return true;
        }

        private bool TryFurnishStaffRoom(RoomPlan room) {
            FurnitureGroup hanger = AtSideWall(FurnitureType.ClothesHanger);
            return TryPlaceAnySide(room, SideDesk()) && TryPlaceAnySide(room, hanger);
        }

        private bool TryFurnishWorkshop(RoomPlan room) {
            FurnitureGroup bench = new FurnitureGroup().Add(FurnitureType.GarageTable, 1, 0, Side.East).KeepClear(0, 0, 1, 4);
            if (!TryPlaceAnySide(room, bench)) {
                return false;
            }

            int shelves = _random.Range(1, 3);
            for (int i = 0; i < shelves; i++) {
                _placer.TryPlace(room, new FurnitureGroup().Add(FurnitureType.HumanShelfes, 0, 0, Side.North).KeepClear(0, -1, 2));
            }

            int crates = _random.Range(1, 3);
            for (int i = 0; i < crates; i++) {
                TryPlaceAnySide(room, new FurnitureGroup().Add(FurnitureType.HumanCrate, 0, 0, Side.West));
            }

            return true;
        }

        // Диван у стены напротив телевизора, а в глубокой комнате — посередине, лицом к нему
        private static FurnitureGroup SofaAndTv(RoomPlan room) {
            int distance = Mathf.Clamp(room.Bounds.height - TvDepth - SofaDepth, MinDistanceToTv, MaxDistanceToTv);
            if (room.Bounds.height > TvDepth + MaxDistanceToTv + SofaDepth) {
                distance = MaxDistanceToTv - 1;
            }

            return new FurnitureGroup()
                .Add(FurnitureType.TvTableBack, 0, 0, Side.South)
                .Add(FurnitureType.SofaFront, 0, TvDepth + distance)
                .Add(FurnitureType.Carpet, 1, TvDepth + distance - 3)
                .KeepClear(0, TvDepth, 4, distance);
        }

        private FurnitureGroup DiningTable() {
            FurnitureGroup group = new FurnitureGroup().Add(FurnitureType.TableDining, 1, 0).Add(FurnitureType.ChairSide, 0, 0);
            if (_random.Chance(0.85f)) {
                group.Add(FurnitureType.ChairSide, 4, 0, Side.None, true);
            }

            if (_random.Chance(0.7f)) {
                group.Add(FurnitureType.ChairFront, 2, 2);
            }

            return group;
        }

        private static FurnitureGroup SmallTable() {
            return new FurnitureGroup().Add(FurnitureType.TableSmall, 1, 0, Side.East).Add(FurnitureType.ChairSide, 0, 0).KeepClear(-1, 0);
        }

        private FurnitureGroup SideDesk() {
            return new FurnitureGroup().Add(_random.Pick(SideDesks), 1, 0, Side.East).Add(FurnitureType.ChairSide, 0, 1).KeepClear(-1, 1);
        }

        private FurnitureGroup FrontDesk() {
            return new FurnitureGroup().Add(_random.Pick(FrontDesks), 0, 1, Side.North).Add(FurnitureType.ChairSide, 1, 0).KeepClear(0, 0);
        }

        // Изголовьем к стене, с проходом и тумбой с каждой стороны
        private static FurnitureGroup DoubleBed(int drawers) {
            FurnitureGroup group = new FurnitureGroup().Add(FurnitureType.BedDouble, 1, 0, Side.North)
                .Add(FurnitureType.Drawer, 0, 3, Side.North, true)
                .KeepClear(0, 0, 1, 3)
                .KeepClear(1, -1, 4);
            return drawers == 1 ? group : group.Add(FurnitureType.Drawer, 5, 3, Side.North).KeepClear(5, 0, 1, 3);
        }

        // Боком к стене, подход только с одной стороны
        private static FurnitureGroup SingleBed() {
            return new FurnitureGroup().Add(FurnitureType.Bed, 1, 0, Side.East).Add(FurnitureType.Drawer, 0, 3, Side.North, true)
                .KeepClear(0, 0, 1, 3);
        }

        private FurnitureGroup SideSofa() {
            return new FurnitureGroup().Add(_random.Pick(SideSofas), 1, 0, Side.East).KeepClear(0, 0, 1, 4);
        }

        // Рисунок тумбы и вешалки одинаково читается у любой боковой стены
        private FurnitureGroup AtSideWall(FurnitureType type) {
            FurnitureGroup group = new FurnitureGroup().Add(type, 1, 0, Side.East).KeepClear(0, 0);
            return _random.Chance(0.5f) ? group : group.Mirror();
        }

        private bool TryPlaceAnySide(RoomPlan room, FurnitureGroup group) {
            FurnitureGroup mirrored = group.Mirror();
            return _random.Chance(0.5f)
                ? _placer.TryPlace(room, group) || _placer.TryPlace(room, mirrored)
                : _placer.TryPlace(room, mirrored) || _placer.TryPlace(room, group);
        }

        private void Chance(float probability, RoomPlan room, FurnitureGroup group, System.Func<Vector2Int, float> preference = null) {
            if (!_random.Chance(probability)) {
                return;
            }

            if (preference == null) {
                TryPlaceAnySide(room, group);
            } else {
                _placer.TryPlace(room, group, preference);
            }
        }

        private System.Func<Vector2Int, float> CloseToCenter(RoomPlan room, int width, int height) {
            return position => 3f * _placer.GetDistanceToWalls(room, new RectInt(position, new Vector2Int(width, height)));
        }

        // Торшер стоит там, где сидят и читают перед сном
        private System.Func<Vector2Int, float> NearSofaOrBed(RoomPlan room) {
            List<Vector2> places = _plan.Furniture
                .Where(f => f.Type is (FurnitureType.SofaFront or FurnitureType.SofaSide1 or FurnitureType.SofaSide2 or
                    FurnitureType.Bed or FurnitureType.BedDouble) && room.Cells.Contains(f.Footprint.position))
                .Select(f => f.Footprint.center)
                .ToList();
            return position => places.Count == 0 ? 0f : -0.6f * places.Min(s => Vector2.Distance(s, position));
        }

        private bool Has(RoomPlan room, params FurnitureType[] types) {
            return _plan.Furniture.Any(f => types.Contains(f.Type) && room.Cells.Contains(f.Footprint.position));
        }

        private static bool IsNear(RoomPlan room, PassagePlan passage) {
            return room.Cells.Contains(passage.Area.position + Vector2Int.up) || room.Cells.Contains(passage.Area.position + Vector2Int.down);
        }
    }
}
