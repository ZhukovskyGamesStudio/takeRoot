using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    // Одноэтажные постройки с плоской крышей: ряд гаражей, трансформаторная будка, тепловой пункт и магазин
    public class UtilityBuildingGenerator {
        private const int MaxAttempts = 50;

        // Бокс внутри 3,5 на 5 метров, между боксами стена
        private const int BoxWidth = 7, BoxDepth = 10, GateWidth = 5;
        private const int HallWidth = 50, HallDepth = 20, BackDepth = 11, BigStoreWidth = 28, StaffWidth = 10;
        private const int ShopWidth = 20, SalesDepth = 9, StoreDepth = 5, StoreWidth = 12;
        // Клеть два с половиной на три метра, между клетями стена
        private const int ShedWidth = 5, ShedDepth = 6, ShedDoorWidth = 2, ShedDoors = 3;
        private const int TransformerWidth = 9, TransformerDepth = 6, TransformerDoorWidth = 2;

        // Одиннадцать на пять с половиной метров вместе со стенами: ряд теплообменников, проход и насосы
        private const int HeatPointWidth = 20, HeatPointDepth = 9, HeatPointDoorWidth = 2;

        // Ворота красят хозяева, соседние одного цвета редкость
        private const int GateColors = 4;

        private readonly Random _random;
        private readonly HouseFurnisher _furnisher;

        public UtilityBuildingGenerator(Random random) {
            _random = random;
            _furnisher = new HouseFurnisher(random);
        }

        // Супермаркет вместе со стенами
        public static readonly Vector2Int SupermarketSize = new(HallWidth + 2, HallDepth + BackDepth + 3);

        public static int CountGarages(int width) => (width - 1) / (BoxWidth + 1);

        public HousePlan GenerateGarages(int count) {
            return Generate(() => {
                HousePlan plan = new() { Scheme = HouseScheme.Garages, Size = new Vector2Int(count * (BoxWidth + 1) + 1, BoxDepth + 2) };
                List<int> colors = Enumerable.Range(0, GateColors).OrderBy(_ => _random.Next()).ToList();
                for (int i = 0; i < count; i++) {
                    int x = i * (BoxWidth + 1) + 1;
                    plan.Rooms.Add(new RoomPlan(RoomType.Garage, new[] { new RectInt(x, 1, BoxWidth, BoxDepth) }));
                    plan.Passages.Add(new PassagePlan { Area = new RectInt(x + (BoxWidth - GateWidth) / 2, 0, GateWidth, 1), HasDoor = true, IsEntrance = true, Door = FurnitureType.GarageGate, DoorView = colors[i % GateColors] });
                }

                return plan;
            });
        }

        public static int CountSheds(int width) => (width - 1) / (ShedWidth + 1);

        public HousePlan GenerateSheds(int count) {
            return Generate(() => {
                HousePlan plan = new() { Scheme = HouseScheme.Sheds, Size = new Vector2Int(count * (ShedWidth + 1) + 1, ShedDepth + 2) };
                int door = _random.Next(ShedDoors);
                for (int i = 0; i < count; i++) {
                    // Соседние двери разные
                    door = (door + _random.Range(1, ShedDoors - 1)) % ShedDoors;
                    int x = i * (ShedWidth + 1) + 1;
                    plan.Rooms.Add(new RoomPlan(RoomType.Shed, new[] { new RectInt(x, 1, ShedWidth, ShedDepth) }));
                    plan.Passages.Add(new PassagePlan { Area = new RectInt(x + _random.Range(1, 2), 0, ShedDoorWidth, 1), HasDoor = true, IsEntrance = true, Door = FurnitureType.ShedDoor, DoorView = door });
                }

                return plan;
            });
        }

        public HousePlan GenerateTransformer() {
            return Generate(() => {
                HousePlan plan = new() { Scheme = HouseScheme.Transformer, Size = new Vector2Int(TransformerWidth + 2, TransformerDepth + 2) };
                plan.Rooms.Add(new RoomPlan(RoomType.Transformer, new[] { new RectInt(1, 1, TransformerWidth, TransformerDepth) }));
                int door = _random.Range(3, TransformerWidth - 3);
                plan.Passages.Add(new PassagePlan { Area = new RectInt(door, 0, TransformerDoorWidth, 1), HasDoor = true, IsEntrance = true, Door = FurnitureType.TransformerDoor });
                return plan;
            });
        }

        // Одно помещение: у дальней стены теплообменники, у передней по сторонам от двери насосы
        public HousePlan GenerateHeatPoint() {
            HousePlan house = Generate(() => {
                HousePlan plan = new() { Scheme = HouseScheme.HeatPoint, Size = new Vector2Int(HeatPointWidth + 2, HeatPointDepth + 2) };
                plan.Rooms.Add(new RoomPlan(RoomType.HeatPoint, new[] { new RectInt(1, 1, HeatPointWidth, HeatPointDepth) }));
                int door = _random.Range(9, HeatPointWidth - 8);
                plan.Passages.Add(new PassagePlan { Area = new RectInt(door, 0, HeatPointDoorWidth, 1), HasDoor = true, IsEntrance = true, Door = FurnitureType.HeatPointDoor });
                // Свет в проходе, над каждой половиной зала
                plan.CeilingLamps.AddRange(new[] { 1, 3 }.Select(quarter => new Vector2Int(HeatPointWidth * quarter / 4, HeatPointDepth / 2 + 1)));
                return plan;
            }, TryFurnishHeatPoint);
            new HeatPointPipes(house).Lay();
            return house;
        }

        private bool TryFurnishHeatPoint(HousePlan plan) {
            return new UtilityFurnisher(plan, new FurniturePlacer(plan, _random), _random).TryFurnish(plan.Rooms[0]);
        }

        // Впереди торговый зал во всю ширину, сзади склад и комната персонала
        public HousePlan GenerateShop() {
            return Generate(() => {
                HousePlan plan = new() { Scheme = HouseScheme.Shop, Size = new Vector2Int(ShopWidth + 2, SalesDepth + StoreDepth + 3) };
                bool isMirrored = _random.Chance(0.5f);
                int wall = SalesDepth + 1, staffWidth = ShopWidth - StoreWidth - 1;
                RectInt At(int x, int y, int width, int height) => new(isMirrored ? ShopWidth + 2 - x - width : x, y, width, height);
                plan.Rooms.Add(new RoomPlan(RoomType.Shop, new[] { new RectInt(1, 1, ShopWidth, SalesDepth) }));
                plan.Rooms.Add(new RoomPlan(RoomType.Storeroom, new[] { At(1, wall + 1, StoreWidth, StoreDepth) }));
                plan.Rooms.Add(new RoomPlan(RoomType.StaffRoom, new[] { At(StoreWidth + 2, wall + 1, staffWidth, StoreDepth) }));
                plan.Passages.Add(new PassagePlan { Area = new RectInt(ShopWidth / 2, 0, 2, 1), HasDoor = true, IsEntrance = true, Door = FurnitureType.ShopDoor });
                plan.Passages.Add(new PassagePlan { Area = At(StoreWidth - 2, wall, 2, 1), HasDoor = true });
                plan.Passages.Add(new PassagePlan { Area = At(ShopWidth - 2, wall, 2, 1), HasDoor = true });
                return plan;
            });
        }

        // Зал с рядами полок и кассами у входа, за ним склад, комната персонала и кабинет
        public HousePlan GenerateSupermarket() {
            return Generate(() => {
                HousePlan plan = new() { Scheme = HouseScheme.Supermarket, Size = SupermarketSize };
                bool isMirrored = _random.Chance(0.5f);
                const int wall = HallDepth + 1, staff = BigStoreWidth + 2, office = staff + StaffWidth + 1;
                RectInt At(int x, int y, int width, int height) => new(isMirrored ? HallWidth + 2 - x - width : x, y, width, height);
                plan.Rooms.Add(new RoomPlan(RoomType.Shop, new[] { new RectInt(1, 1, HallWidth, HallDepth) }));
                plan.Rooms.Add(new RoomPlan(RoomType.Storeroom, new[] { At(1, wall + 1, BigStoreWidth, BackDepth) }));
                plan.Rooms.Add(new RoomPlan(RoomType.StaffRoom, new[] { At(staff, wall + 1, StaffWidth, BackDepth) }));
                plan.Rooms.Add(new RoomPlan(RoomType.Study, new[] { At(office, wall + 1, HallWidth + 1 - office, BackDepth) }));
                // Двойные двери
                foreach (bool isRight in new[] { false, true }) {
                    plan.Passages.Add(new PassagePlan { Area = new RectInt(HallWidth / 2 + (isRight ? 1 : -1), 0, 2, 1), HasDoor = true, IsEntrance = true, Door = FurnitureType.ShopDoor, IsMirrored = isRight });
                }

                foreach (int x in new[] { BigStoreWidth / 2, staff + 1, office + 1 }) {
                    plan.Passages.Add(new PassagePlan { Area = At(x, wall, 2, 1), HasDoor = true });
                }

                return plan;
            });
        }

        private HousePlan Generate(System.Func<HousePlan> create, System.Func<HousePlan, bool> tryFurnish = null) {
            foreach (int _ in Enumerable.Range(0, MaxAttempts)) {
                HousePlan plan = create();
                plan.BuildWalls();
                if (tryFurnish?.Invoke(plan) ?? _furnisher.TryFurnish(plan)) {
                    new WindowPlacer(plan).PlaceAll();
                    new WallItemsPlacer(plan, _random).HangAll(0f);
                    new CeilingLampsPlacer(plan, _random).PlaceAll();
                    HouseNetworksPlanner.PlanAll(plan);
                    return plan;
                }
            }

            throw new System.InvalidOperationException("No furnished utility building");
        }
    }
}
