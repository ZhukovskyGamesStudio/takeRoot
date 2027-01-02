using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    // Торговый зал и служебные комнаты магазина
    public class ShopFurnisher : RoomFurnisher {
        private const int ShelfViews = 5, FridgeViews = 3;

        public ShopFurnisher(HousePlan plan, FurniturePlacer placer, Random random) : base(plan, placer, random) { }

        public override bool TryFurnish(RoomPlan room) {
            return room.Type switch {
                RoomType.Shop => Plan.IsSupermarket ? TryFurnishSupermarket(room) : TryFurnishShop(room),
                RoomType.Storeroom => TryFurnishStoreroom(room),
                RoomType.Study => TryFurnishOffice(room),
                _ => TryFurnishStaffRoom(room)
            };
        }

        // Продавец за прилавком, товар у него за спиной. Двери в задние комнаты остаются свободны
        private bool TryFurnishShop(RoomPlan room) {
            const int counterRow = 3, passage = 3;
            RectInt area = room.Bounds;
            Queue<int> fridges = new(Repeat(Shuffled(FridgeViews)));
            AddShelvesAtBackWall(area);
            if (Plan.Passages.First(p => p.IsEntrance) is { Outside: not Side.South } door) {
                AddSelfService(area, door);
                return true;
            }

            // Витрины и касса в ряд до самой стены, с другого края проход для продавца
            bool isPassageOnRight = Random.Chance(0.5f);
            int units = (area.width - passage) / FurnitureShapes.Get(FurnitureType.ShopCounter).Width, counter = Random.Range(0, units - 1);
            for (int i = 0; i < units; i++) {
                bool isCounter = i == counter;
                FurnitureType type = isCounter ? FurnitureType.ShopCounter : FurnitureType.ShopFridge;
                int width = FurnitureShapes.Get(type).Width, x = isPassageOnRight ? area.xMin + i * width : area.xMax - (i + 1) * width;
                Plan.Furniture.Add(new FurniturePlan { Type = type, Position = new Vector2Int(x, area.yMin + counterRow), View = isCounter ? 0 : fridges.Dequeue() });
            }

            return true;
        }

        // Вход сбоку или сзади: продавцу не отгородить зал от двери. Ряды полок и ларей поперёк зала, касса у самого входа
        private void AddSelfService(RectInt area, PassagePlan door) {
            const int rowStep = 5, aisle = 3, fromDoor = 2;
            int till = FurnitureShapes.Get(FurnitureType.ShopCheckout).Width, shelf = FurnitureShapes.Get(FurnitureType.ShopShelf).Width;
            if (door.Outside == Side.North) {
                // Зал неглубокий: одна касса сбоку от двери, под окнами овощи и заморозка
                int count = (area.width - 2 * aisle) / (shelf + 1), left = area.xMin + aisle;
                AddRow(new Vector2Int(left, area.yMin + 1), Enumerable.Range(0, count).Select(i => i % 3 == 2 ? FurnitureType.FreezerChest : FurnitureType.VegetableStand), null);
                return;
            }

            bool isDoorOnRight = door.Outside == Side.East;
            Queue<int> shelves = new(Repeat(Shuffled(ShelfViews)));
            int x = isDoorOnRight ? area.xMin : area.xMax - shelf;
            for (int y = area.yMax - 1 - rowStep; y >= area.yMin + 1; y -= rowStep) {
                // Перед дверью свободно
                if (y > door.Area.yMax + fromDoor || y < door.Area.yMin - fromDoor) {
                    AddRow(new Vector2Int(x, y), new[] { FurnitureType.ShopShelf }, shelves);
                }
            }

            Plan.Furniture.Add(new FurniturePlan { Type = FurnitureType.ShopCheckout, Position = new Vector2Int(isDoorOnRight ? area.xMax - till : area.xMin, door.Area.yMax + fromDoor) });
        }

        // Самообслуживание: ряды полок с проходами, в ближнем ряду холодильники и овощи, кассы между ними и выходом
        private bool TryFurnishSupermarket(RoomPlan room) {
            const int rowStep = 6, block = 12, aisle = 3;
            RectInt area = room.Bounds;
            AddShelvesAtBackWall(area);
            int count = (area.width - aisle) / (block + aisle), left = area.xMin + (area.width - count * block - (count - 1) * aisle) / 2;
            bool isTillOnLeft = Random.Chance(0.5f);
            // Один ряд полок короче остальных: там разложили акцию
            int shortBlock = Random.Next(count);
            for (int row = 1; row <= 2; row++) {
                Queue<int> shelves = new(Repeat(Shuffled(ShelfViews)));
                for (int i = 0; i < count; i++) {
                    // Считая от стены с кассами
                    int fromTills = isTillOnLeft ? i : count - 1 - i;
                    Vector2Int place = new(left + i * (block + aisle), area.yMax - 1 - row * rowStep);
                    if (row == 1 || fromTills == 0) {
                        AddRow(place, Enumerable.Repeat(FurnitureType.ShopShelf, row == 1 && i == shortBlock ? 3 : 4), shelves);
                    } else if (fromTills == 1) {
                        AddRow(place, new[] { FurnitureType.ShopFridge, FurnitureType.ShopFridge, FurnitureType.FreezerChest }, new Queue<int>(Repeat(Shuffled(FridgeViews))));
                    } else {
                        AddRow(place, Enumerable.Repeat(FurnitureType.VegetableStand, 3), null);
                    }
                }
            }

            AddTills(area, isTillOnLeft);
            return true;
        }

        private void AddRow(Vector2Int place, IEnumerable<FurnitureType> types, Queue<int> views) {
            int x = place.x;
            foreach (FurnitureType type in types) {
                bool hasViews = type is FurnitureType.ShopShelf or FurnitureType.ShopFridge;
                Plan.Furniture.Add(new FurniturePlan { Type = type, Position = new Vector2Int(x, place.y), View = hasViews ? views.Dequeue() : 0 });
                x += FurnitureShapes.Get(type).Width;
            }
        }

        // Две кассы у выхода, за ними прилавок с весами, по другую сторону двери корзины
        private void AddTills(RectInt area, bool isTillOnLeft) {
            const int tillRow = 3, tillStep = 6, fromDoor = 3;
            List<RectInt> doors = Plan.Passages.Where(p => p.IsEntrance).Select(p => p.Area).ToList();
            int doorLeft = doors.Min(d => d.xMin), doorRight = doors.Max(d => d.xMax);
            FurnitureType[] tills = { FurnitureType.ShopCheckout, FurnitureType.ShopCheckout, FurnitureType.ShopCounter };
            for (int i = 0; i < tills.Length; i++) {
                int width = FurnitureShapes.Get(tills[i]).Width, x = isTillOnLeft ? doorLeft - fromDoor - width - i * tillStep : doorRight + fromDoor + i * tillStep;
                Plan.Furniture.Add(new FurniturePlan { Type = tills[i], Position = new Vector2Int(x, area.yMin + tillRow) });
            }

            for (int i = 0; i < 2; i++) {
                Plan.Furniture.Add(new FurniturePlan { Type = FurnitureType.ShoppingBaskets, Position = new Vector2Int(isTillOnLeft ? doorRight + 1 + i : doorLeft - 2 - i, area.yMin + 1) });
            }
        }

        private void AddShelvesAtBackWall(RectInt area) {
            // В большом зале полки идут по второму кругу, рядом одинаковых всё равно нет
            Queue<int> shelves = new(Repeat(Shuffled(ShelfViews)));
            List<RectInt> doors = Plan.Passages.Where(p => p.Area.y == area.yMax).Select(p => p.Area).OrderBy(d => d.x).ToList();
            int[] edges = doors.SelectMany(d => new[] { d.xMin, d.xMax }).Prepend(area.xMin).Append(area.xMax).ToArray();
            List<RangeInt> gaps = Enumerable.Range(0, edges.Length / 2).Select(i => new RangeInt(edges[i * 2], edges[i * 2 + 1] - edges[i * 2])).ToList();
            int shelfWidth = FurnitureShapes.Get(FurnitureType.ShopShelf).Width;
            List<RangeInt> wide = gaps.Where(g => g.length >= shelfWidth).ToList();
            // Длинный ряд высоких полок закрыл бы комнату соседей за стеной
            const int longRow = 6;
            List<RangeInt> low = wide.Where(g => g.length >= longRow && Plan.GetRoom(new Vector2Int(g.start + g.length / 2, area.yMax + 1)) == null).ToList();
            foreach (RangeInt gap in low) {
                AddLowGoods(gap, area.yMax - 2, doors.Any(d => d.xMax == gap.start));
            }

            wide = wide.Except(low).ToList();
            if (wide.Count == 0) {
                return;
            }

            RangeInt withCooler = wide[Random.Next(wide.Count)];
            foreach (RangeInt gap in wide) {
                int count = gap.length / shelfWidth;
                // Холодильник уже полки, свободная клетка остаётся у двери
                bool isDoorOnLeft = doors.Any(d => d.xMax == gap.start), hasCooler = gap.Equals(withCooler);
                int coolerSlot = !hasCooler ? -1 : isDoorOnLeft ? 0 : count - 1;
                for (int i = 0; i < count; i++) {
                    bool isCooler = i == coolerSlot;
                    Plan.Furniture.Add(new FurniturePlan {
                        Type = isCooler ? FurnitureType.ShopCooler : FurnitureType.ShopShelf, Wall = Side.North, View = isCooler ? 0 : shelves.Dequeue(),
                        Position = new Vector2Int(gap.start + i * shelfWidth + (isCooler && isDoorOnLeft ? 1 : 0), area.yMax - 1)
                    });
                }
            }
        }

        // Развалы с овощами и ларь с заморозкой, у двери остаётся свободная клетка
        private void AddLowGoods(RangeInt gap, int y, bool isDoorOnLeft) {
            int stand = FurnitureShapes.Get(FurnitureType.VegetableStand).Width, freezer = FurnitureShapes.Get(FurnitureType.FreezerChest).Width;
            List<FurnitureType> types = Enumerable.Repeat(FurnitureType.VegetableStand, Mathf.Min(2, gap.length / stand)).ToList();
            if (gap.length >= types.Count * stand + freezer) {
                types.Add(FurnitureType.FreezerChest);
            }

            int width = types.Sum(t => FurnitureShapes.Get(t).Width);
            AddRow(new Vector2Int(isDoorOnLeft ? gap.end - width : gap.start, y), types, null);
        }

        // Стеллажи и ящики вдоль стен, в большом складе кучи товара на поддонах
        private bool TryFurnishStoreroom(RoomPlan room) {
            const int cellsPerShelf = 45, cellsPerCrate = 25, cellsForPallets = 120, cellsPerPallet = 45;
            if (room.Cells.Count >= cellsForPallets) {
                for (int i = room.Cells.Count / cellsPerPallet; i > 0; i--) {
                    Placer.TryPlace(room, FurnitureSets.Pallet(Random));
                }
            }

            for (int i = Random.Range(1, 2) + room.Cells.Count / cellsPerShelf; i > 0; i--) {
                Placer.TryPlace(room, FurnitureSets.AtBackWall(FurnitureType.HumanShelfes));
            }

            for (int i = Random.Range(2, 4) + room.Cells.Count / cellsPerCrate; i > 0; i--) {
                TryPlaceAnySide(room, FurnitureSets.InCorner(Random.Chance(0.4f) ? FurnitureType.Boxes : FurnitureType.HumanCrate));
            }

            return true;
        }

        // Здесь переодеваются, пьют чай и заполняют накладные
        private bool TryFurnishStaffRoom(RoomPlan room) {
            if (!TryPlaceAnySide(room, FurnitureSets.SideDesk(Random)) || !TryPlaceAnySide(room, FurnitureSets.AtSideWall(FurnitureType.ClothesHanger))) {
                return false;
            }

            Chance(0.8f, room, FurnitureSets.AtSideWall(FurnitureType.Fridge));
            TryPlaceFirst(room, FurnitureSets.DiningTableAtWall(2), FurnitureSets.SmallTable(2), FurnitureSets.SmallTable(1));
            Chance(0.5f, room, new FurnitureGroup().Add(Random.Pick(FurnitureSets.SideSofas), 1, 0, Side.East).KeepClear(0, 0, 1, 4));
            Chance(0.6f, room, FurnitureSets.AtSideWall(FurnitureType.Drawer));
            return true;
        }

        // Стол заведующего, папки и второй стол для бумаг
        private bool TryFurnishOffice(RoomPlan room) {
            if (!TryPlaceFirst(room, FurnitureSets.SideDesk(Random), FurnitureSets.FrontDesk(Random))) {
                return false;
            }

            foreach (FurnitureType shelf in new[] { FurnitureType.OfficeBookshelf1, FurnitureType.OfficeBookshelf2 }.OrderBy(_ => Random.Next())) {
                TryPlaceAnySide(room, FurnitureSets.AtBackWall(shelf));
            }

            Chance(0.7f, room, FurnitureSets.FrontDesk(Random));
            Chance(0.6f, room, FurnitureSets.AtBackWall(Random.Chance(0.5f) ? FurnitureType.Ficus : FurnitureType.Sansevieria));
            Chance(0.6f, room, FurnitureSets.AtSideWall(FurnitureType.ClothesHanger));
            return true;
        }

        private static IEnumerable<int> Repeat(IEnumerable<int> views) => Enumerable.Repeat(views, 6).SelectMany(v => v);

        private IEnumerable<int> Shuffled(int count) => Enumerable.Range(0, count).OrderBy(_ => Random.Next()).ToList();
    }
}
