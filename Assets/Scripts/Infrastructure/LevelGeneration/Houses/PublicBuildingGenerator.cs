using System.Collections.Generic;
using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    // Школа или детский сад. Планировка типовая, поэтому мебель стоит на своих местах, а не ищет их, как в квартире
    public abstract class PublicBuildingGenerator {
        protected const int DoorWidth = 2, ArchWidth = 3;

        private static readonly List<FurnitureType> Desks = new() { FurnitureType.OfficeTable1, FurnitureType.OfficeTable2, FurnitureType.OfficeTable3 };

        protected readonly Random Random;

        protected PublicBuildingGenerator(Random random) {
            Random = random;
        }

        protected abstract int StoreysCount { get; }

        // План первого этажа, остальные в его Upper
        public HousePlan Generate() {
            HousePlan above = null;
            for (int storey = StoreysCount - 1; storey >= 0; storey--) {
                HousePlan plan = CreateStorey(storey);
                plan.BuildWalls();
                new WindowPlacer(plan).PlaceAll();
                new CurtainsPlacer(Random).HangAll(plan);
                new WallItemsPlacer(plan, Random).HangAll(0f);
                plan.Upper = above;
                above = plan;
            }

            BasementGenerator.TryAdd(above);
            HouseNetworksPlanner.PlanAll(above);
            return above;
        }

        protected abstract HousePlan CreateStorey(int storey);

        protected static void AddRoom(HousePlan plan, RoomType type, params RectInt[] parts) => plan.Rooms.Add(new RoomPlan(type, parts));

        protected static void AddDoor(HousePlan plan, int x, int y, bool isEntrance = false) {
            plan.Passages.Add(new PassagePlan { Area = new RectInt(x, y, DoorWidth, 1), HasDoor = true, IsEntrance = isEntrance });
        }

        protected static void AddArch(HousePlan plan, RectInt area) => plan.Passages.Add(new PassagePlan { Area = area });

        protected static void Put(HousePlan plan, FurnitureType type, int x, int y, Side wall = Side.None, int view = 0, bool isMirrored = false) {
            // Приборы и вешалки у правой стены — отражение тех, что у левой
            isMirrored |= wall == Side.East && type is (FurnitureType.Toilet or FurnitureType.Sink);
            plan.Furniture.Add(new FurniturePlan { Type = type, Position = new Vector2Int(x, y), Wall = wall, IsMirrored = isMirrored, View = view });
        }

        // Плита, рабочий стол с мойкой и холодильник вдоль дальней стены, дверь между плитой и столом
        protected static void PutKitchen(HousePlan plan, RectInt room) {
            const int counterWidth = 6, fridgeDepth = 3;
            int wall = room.yMax - 1;
            Put(plan, FurnitureType.KitchenStove, room.xMin, wall, Side.North);
            Put(plan, FurnitureType.Kitchen, room.xMax - counterWidth, wall - 1, Side.North);
            Put(plan, FurnitureType.Fridge, room.xMax - 1, wall - fridgeDepth, Side.East);
            Put(plan, FurnitureType.TableDining, room.xMin + 3, room.yMin + room.height / 2 - 1);
            foreach (int y in new[] { 1, 3 }) {
                Put(plan, FurnitureType.HumanCrate, room.xMin, room.yMin + y, Side.West);
            }
        }

        // Стол, за ним лицом к нам стул
        protected void PutDesk(HousePlan plan, int x, int y) {
            Put(plan, Random.Pick(Desks), x, y);
            Put(plan, FurnitureType.ChairFront, x + 1, y + 1);
        }

        protected static void Hang(HousePlan plan, WallItemType type, int x, int wallY) {
            plan.WallItems.Add(new WallItemPlan { Type = type, Position = new Vector2Int(x, wallY) });
        }
    }
}
