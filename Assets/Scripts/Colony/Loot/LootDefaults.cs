using System.Collections.Generic;
using System.Linq;
using LevelGeneration;
using F = LevelGeneration.FurnitureType;
using R = ResourceType;
using P = LevelGeneration.RoomType;

namespace Survival {
    // Значения, пока в LootConfig не вписаны свои
    public static class LootDefaults {
        private static readonly P[] Anywhere = { };
        private static readonly F[] Shelves = { F.HumanShelfes, F.HumanCrate, F.Boxes, F.BasementShelf, F.BasementJunk };
        private static readonly F[] Bookshelves = { F.Bookshelf, F.OfficeBookshelf1, F.OfficeBookshelf2, F.WallUnit };
        private static readonly F[] Cars = {
            F.CarSedan, F.CarHatchback, F.CityHatch, F.CitySedan, F.Crossover, F.CityHatchRear, F.CitySedanRear, F.CrossoverRear, F.CityHatchFront,
            F.CitySedanFront, F.CrossoverFront
        };

        public static List<SearchTable> GetSearch() => new() {
            // Медкабинет: бинты и пузырьки
            new SearchTable(Shelves.Concat(Bookshelves).Append(F.Drawer).Append(F.Commode), new[] { P.MedicalRoom }, Loot(R.Cloth, 0.8f, 1, 3), Loot(R.EmptyBottle, 0.6f, 1, 2)),
            new SearchTable(Shelves, new[] { P.Workshop, P.Garage },
                Loot(R.MetalScraps, 0.55f, 1, 3), Loot(R.Wire, 0.35f, 1, 2), Loot(R.Oil, 0.3f, 1, 2), Loot(R.Screwdriver, 0.22f), Loot(R.Handle, 0.2f), Loot(R.Hammer, 0.12f)),
            new SearchTable(Shelves, new[] { P.Shed },
                Loot(R.Coal, 0.8f, 6, 12), Loot(R.Seeds, 0.25f, 1, 2), Loot(R.Fertilizer, 0.2f, 1, 2), Loot(R.Dirt, 0.6f, 3, 6), Loot(R.Handle, 0.2f), Loot(R.Hammer, 0.1f)),
            new SearchTable(Shelves, new[] { P.Cellar },
                Loot(R.Coal, 0.8f, 5, 10), Loot(R.Potato, 0.5f, 1, 4), Loot(R.EmptyBottle, 0.5f, 1, 2), Loot(R.Dirt, 0.3f, 2, 5), Loot(R.Seeds, 0.15f)),
            new SearchTable(Shelves, new[] { P.BasementUtility, P.BasementPassage, P.HeatPoint },
                Loot(R.Coal, 0.7f, 5, 9), Loot(R.MetalScraps, 0.4f, 1, 2), Loot(R.Wire, 0.2f), Loot(R.Cloth, 0.2f)),
            new SearchTable(Shelves, new[] { P.BasementStorage },
                Loot(R.EmptyBottle, 0.4f, 1, 2), Loot(R.MetalScraps, 0.3f, 1, 2), Loot(R.Cloth, 0.3f, 1, 2), Loot(R.Coal, 0.4f, 3, 7), Loot(R.Dirt, 0.35f, 3, 6), Loot(R.Wire, 0.25f),
                Loot(R.Potato, 0.15f, 1, 2), Loot(R.Seeds, 0.1f), Loot(R.Screwdriver, 0.08f), Loot(R.Microchip, 0.06f)),
            new SearchTable(Shelves, new[] { P.Pantry, P.Kitchen, P.Storeroom, P.CanteenKitchen, P.Shop },
                Loot(R.Beans, 0.35f, 1, 2), Loot(R.Potato, 0.35f, 1, 3), Loot(R.EmptyBottle, 0.4f, 1, 2), Loot(R.Oil, 0.2f), Loot(R.Seeds, 0.12f)),
            new SearchTable(Shelves, Anywhere,
                Loot(R.Cloth, 0.25f, 1, 2), Loot(R.EmptyBottle, 0.3f), Loot(R.Wire, 0.18f), Loot(R.MetalScraps, 0.2f), Loot(R.Seeds, 0.05f), Loot(R.Microchip, 0.04f)),

            new SearchTable(new[] { F.Wardrobe, F.WardrobeSide, F.Commode, F.CommodeSide, F.Hallway, F.CoatRack }, Anywhere,
                Loot(R.Cloth, 0.55f, 1, 2), Loot(R.EmptyBottle, 0.05f), Loot(R.Screwdriver, 0.03f)),
            new SearchTable(new[] { F.WashingMachine, F.KidsLockers, F.ShoeBench }, Anywhere, Loot(R.Cloth, 0.25f)),
            new SearchTable(Bookshelves, Anywhere, Loot(R.Wire, 0.12f), Loot(R.Cloth, 0.1f), Loot(R.EmptyBottle, 0.08f), Loot(R.Microchip, 0.06f), Loot(R.Seeds, 0.05f)),
            new SearchTable(new[] { F.Drawer, F.OfficeTable1, F.OfficeTable2, F.OfficeTable3, F.OfficeTable4, F.OfficeTable5, F.ComputerDesk, F.TvTable, F.TvTableBack }, Anywhere,
                Loot(R.Wire, 0.15f), Loot(R.Microchip, 0.03f), Loot(R.Screwdriver, 0.05f), Loot(R.Cloth, 0.08f), Loot(R.EmptyBottle, 0.08f)),
            new SearchTable(new[] { F.Kitchen, F.MicrowaveCabinet }, Anywhere,
                Loot(R.EmptyBottle, 0.4f, 1, 2), Loot(R.Potato, 0.3f, 1, 3), Loot(R.Beans, 0.25f, 1, 2), Loot(R.Oil, 0.2f), Loot(R.Seeds, 0.15f, 1, 2)),
            new SearchTable(new[] { F.Fridge }, Anywhere, Loot(R.EmptyBottle, 0.3f, 1, 2), Loot(R.Potato, 0.25f, 1, 2), Loot(R.Oil, 0.12f), Loot(R.Seeds, 0.04f)),
            new SearchTable(new[] { F.KitchenStove }, Anywhere, Loot(R.Oil, 0.15f), Loot(R.MetalScraps, 0.2f)),
            new SearchTable(new[] { F.Sink }, Anywhere, Loot(R.EmptyBottle, 0.25f), Loot(R.Cloth, 0.12f)),
            new SearchTable(new[] { F.ToyShelf }, Anywhere, Loot(R.Cloth, 0.25f), Loot(R.Microchip, 0.12f), Loot(R.Wire, 0.12f)),

            new SearchTable(new[] { F.GarageTable }, Anywhere,
                Loot(R.MetalScraps, 0.7f, 1, 3), Loot(R.Wire, 0.45f, 1, 2), Loot(R.Oil, 0.4f, 1, 2), Loot(R.Screwdriver, 0.35f), Loot(R.Hammer, 0.25f), Loot(R.Microchip, 0.1f)),
            new SearchTable(new[] { F.PotatoBin }, Anywhere, Loot(R.Potato, 0.9f, 3, 6), Loot(R.Dirt, 0.6f, 1, 3)),
            new SearchTable(new[] { F.Barrel }, Anywhere, Loot(R.Fertilizer, 0.3f), Loot(R.EmptyBottle, 0.2f)),
            new SearchTable(new[] { F.VegetableBed }, Anywhere, Loot(R.Potato, 0.6f, 1, 3), Loot(R.Seeds, 0.35f, 1, 2), Loot(R.SunflowerHead, 0.15f)),
            new SearchTable(Cars, Anywhere, Loot(R.Oil, 0.3f), Loot(R.Wire, 0.3f, 1, 2), Loot(R.Cloth, 0.25f), Loot(R.Screwdriver, 0.15f), Loot(R.EmptyBottle, 0.3f)),
            new SearchTable(new[] { F.GarbageContainer, F.GarbageBin, F.StreetBin }, Anywhere,
                Loot(R.EmptyBottle, 0.7f, 1, 3), Loot(R.MetalScraps, 0.35f, 1, 2), Loot(R.Cloth, 0.3f), Loot(R.Wire, 0.15f)),

            // Целая площадка с баками
            new SearchTable(new[] { F.TrashSite }, Anywhere,
                Loot(R.EmptyBottle, 1f, 4, 8), Loot(R.MetalScraps, 1f, 3, 6), Loot(R.Cloth, 0.9f, 2, 4), Loot(R.Wire, 0.8f, 1, 3), Loot(R.Microchip, 0.6f, 1, 2)),

            new SearchTable(new[] { F.ShopShelf }, Anywhere,
                Loot(R.EmptyBottle, 0.4f, 1, 3), Loot(R.Beans, 0.4f, 1, 3), Loot(R.Oil, 0.3f, 1, 2), Loot(R.Seeds, 0.3f, 1, 2), Loot(R.Fertilizer, 0.1f), Loot(R.Cloth, 0.25f, 1, 2), Loot(R.Coal, 0.2f, 2, 4)),
            new SearchTable(new[] { F.ShopFridge, F.FreezerChest, F.ShopCooler }, Anywhere, Loot(R.EmptyBottle, 0.6f, 1, 3), Loot(R.Potato, 0.2f, 1, 3)),
            new SearchTable(new[] { F.VegetableStand }, Anywhere, Loot(R.Potato, 0.8f, 2, 5), Loot(R.SunflowerHead, 0.4f, 1, 2), Loot(R.Seeds, 0.4f, 1, 2)),
            new SearchTable(new[] { F.ShopCounter, F.ShopCheckout }, Anywhere, Loot(R.Microchip, 0.35f), Loot(R.Wire, 0.35f), Loot(R.Cloth, 0.2f))
        };

        public static List<DismantleTable> GetDismantle() => new() {
            new DismantleTable(new[] { F.Wardrobe, F.WardrobeSide, F.Bookshelf, F.WallUnit, F.OfficeBookshelf1, F.OfficeBookshelf2, F.Hallway, F.KidsLockers, F.ToyShelf }, 150,
                Loot(R.Planks, 1f, 4, 6), Loot(R.Handle, 0.1f)),
            new DismantleTable(new[] { F.Commode, F.CommodeSide, F.TableDining, F.CanteenTable, F.KidsTable, F.HumanShelfes, F.OfficeTable4, F.OfficeTable5, F.BasementShelf, F.PotatoBin }, 100,
                Loot(R.Planks, 1f, 2, 4)),
            new DismantleTable(new[] { F.Drawer, F.TableSmall, F.CoffeeTable, F.ShoeBench, F.CoatRack, F.GymBench, F.HumanCrate, F.OfficeTable1, F.OfficeTable2, F.OfficeTable3, F.DogHouse, F.Bench }, 75,
                Loot(R.Planks, 1f, 1, 3)),
            new DismantleTable(new[] { F.ChairFront, F.ChairSide, F.ClothesHanger }, 50, Loot(R.Planks, 0.8f, 1, 2), Loot(R.Handle, 0.15f)),
            new DismantleTable(new[] { F.SchoolDesk }, 75, Loot(R.Planks, 1f, 1, 2), Loot(R.MetalScraps, 0.6f)),
            new DismantleTable(new[] { F.Woodpile, F.Boards }, 100, Loot(R.Planks, 1f, 5, 9), Loot(R.Handle, 0.3f, 1, 2)),
            new DismantleTable(new[] { F.SofaFront, F.SofaSide1, F.SofaSide2, F.BedDouble, F.BunkBed }, 125, Loot(R.Cloth, 0.8f, 1, 2), Loot(R.Planks, 1f, 2, 4)),
            new DismantleTable(new[] { F.Bed, F.Armchair, F.ArmchairSide, F.Crib, F.KidsCots }, 100, Loot(R.Cloth, 0.8f), Loot(R.Planks, 0.9f, 1, 3)),
            new DismantleTable(new[] { F.Mattress, F.Carpet, F.CarpetClassic, F.CarpetModern }, 50, Loot(R.Cloth, 0.8f)),
            new DismantleTable(new[] { F.Curtains }, 25, Loot(R.Cloth, 1f, 1, 2)),
            new DismantleTable(new[] { F.BathMat }, 25, Loot(R.Cloth, 0.2f)),
            new DismantleTable(new[] { F.TvTable, F.TvTableBack, F.ComputerDesk }, 100, Loot(R.Microchip, 0.35f), Loot(R.Wire, 1f), Loot(R.Planks, 1f, 1, 3)),
            new DismantleTable(new[] { F.WashingMachine, F.Fridge, F.FreezerChest, F.ShopFridge, F.ShopCooler }, 200,
                Loot(R.MetalScraps, 1f, 3, 5), Loot(R.Wire, 0.5f, 1, 2), Loot(R.Microchip, 0.04f)),
            new DismantleTable(new[] { F.KitchenStove }, 150, Loot(R.MetalScraps, 1f, 3, 5), Loot(R.Wire, 0.2f)),
            new DismantleTable(new[] { F.MicrowaveCabinet, F.Vacuum }, 75, Loot(R.Wire, 1f), Loot(R.MetalScraps, 0.8f, 1, 2), Loot(R.Microchip, 0.3f)),
            new DismantleTable(new[] { F.FloorLamp }, 50, Loot(R.Wire, 0.35f), Loot(R.MetalScraps, 0.5f)),
            new DismantleTable(new[] { F.Kitchen }, 200, Loot(R.Planks, 1f, 3, 5), Loot(R.MetalScraps, 0.5f, 1, 2)),
            new DismantleTable(new[] { F.Bath, F.Shower, F.Sink }, 150, Loot(R.MetalScraps, 1f, 1, 3)),
            new DismantleTable(new[] { F.Toilet }, 100),
            new DismantleTable(new[] { F.Bicycle, F.Stroller, F.DryingRack, F.IroningBoard, F.Stepladder, F.ShoppingBaskets, F.MailboxesFloor, F.GarbageBin }, 75,
                Loot(R.MetalScraps, 1f, 1, 3)),
            new DismantleTable(new[] { F.StreetBin }, 50, Loot(R.MetalScraps, 1f)),
            new DismantleTable(new[] { F.TrashSite }, 600, Loot(R.MetalScraps, 1f, 6, 10), Loot(R.Planks, 1f, 2, 4)),
            new DismantleTable(new[] { F.GarageTable }, 150, Loot(R.MetalScraps, 1f, 2, 3), Loot(R.Planks, 1f)),
            new DismantleTable(new[] { F.ShopShelf, F.ShopCounter, F.ShopCheckout, F.VegetableStand, F.GarbageContainer }, 125, Loot(R.MetalScraps, 1f, 2, 4), Loot(R.Planks, 0.4f, 1, 2)),
            new DismantleTable(new[] { F.Ficus, F.Sansevieria }, 25, Loot(R.Dirt, 1f, 2, 3)),
            new DismantleTable(new[] { F.VegetableBed }, 75, Loot(R.Dirt, 1f, 4, 7)),
            new DismantleTable(new[] { F.Barrel }, 100, Loot(R.MetalScraps, 1f, 1, 2)),
            new DismantleTable(new[] { F.Boxes, F.BasementJunk }, 50, Loot(R.Planks, 0.4f), Loot(R.MetalScraps, 0.4f), Loot(R.Cloth, 0.2f)),
            new DismantleTable(Cars, 600, Loot(R.MetalScraps, 1f, 6, 10), Loot(R.Wire, 1f, 2, 4), Loot(R.Cloth, 1f, 1, 3), Loot(R.Microchip, 0.5f, 1, 2))
        };

        public static List<DoorTable> GetDoors() => new() {
            new DoorTable { Door = F.Door, Health = 200, Loot = { Loot(R.Planks, 1f, 2, 3) } },
            new DoorTable { Door = F.StorageDoor, Health = 125, Loot = { Loot(R.Planks, 1f, 2, 3) } },
            new DoorTable { Door = F.ShedDoor, Health = 150, Loot = { Loot(R.Planks, 1f, 2, 3) } },
            new DoorTable { Door = F.ShopDoor, Health = 250, IsMetal = true, Loot = { Loot(R.MetalScraps, 1f, 1, 2) } },
            new DoorTable { Door = F.BasementDoor, Health = 400, IsMetal = true, Loot = { Loot(R.MetalScraps, 1f, 2, 3) } },
            new DoorTable { Door = F.TransformerDoor, Health = 400, IsMetal = true, Loot = { Loot(R.MetalScraps, 1f, 2, 3) } },
            new DoorTable { Door = F.SideEntranceDoor, Health = 300, IsMetal = true, Loot = { Loot(R.MetalScraps, 1f, 1, 2) } },
            new DoorTable { Door = F.SideShopDoor, Health = 250, IsMetal = true, Loot = { Loot(R.MetalScraps, 1f, 1, 2) } },
            new DoorTable { Door = F.HeatPointDoor, Health = 400, IsMetal = true, Loot = { Loot(R.MetalScraps, 1f, 2, 3) } },
            new DoorTable { Door = F.GarageGate, Health = 500, IsMetal = true, Loot = { Loot(R.MetalScraps, 1f, 3, 5) } }
        };

        private static LootChance Loot(R type, float chance, int min = 1, int max = 1) => new(type, chance, min, max);
    }
}
