using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Сколько места предмет занимает на полу и на сколько клеток вверх его рисунок закрывает то, что позади
    public class FurnitureShape {
        public readonly int Width, Depth, FootprintOffset;
        public readonly float Height;

        public FurnitureShape(int width, int depth, float height, int footprintOffset = 0) {
            Width = width;
            Depth = depth;
            Height = height;
            FootprintOffset = footprintOffset;
        }

        public RectInt GetFootprint(Vector2Int position) {
            return new RectInt(position.x, position.y + FootprintOffset, Width, Depth);
        }
    }

    public static class FurnitureShapes {
        private static readonly Dictionary<FurnitureType, FurnitureShape> Shapes = new() {
            { FurnitureType.Bath, new FurnitureShape(3, 2, 1.94f) },
            { FurnitureType.Bookshelf, new FurnitureShape(4, 1, 4.72f) },
            { FurnitureType.Bush, new FurnitureShape(3, 2, 2.16f) },
            { FurnitureType.Carpet, new FurnitureShape(2, 3, 2.81f) },
            { FurnitureType.ChairFront, new FurnitureShape(1, 1, 2.41f) },
            { FurnitureType.ChairSide, new FurnitureShape(1, 1, 2.47f) },
            { FurnitureType.ClothesHanger, new FurnitureShape(1, 1, 3.13f) },
            { FurnitureType.Drawer, new FurnitureShape(1, 1, 2.09f) },
            { FurnitureType.Fridge, new FurnitureShape(1, 3, 4.81f) },
            { FurnitureType.GarageTable, new FurnitureShape(2, 4, 5.03f) },
            { FurnitureType.GarbageContainer, new FurnitureShape(3, 2, 3.28f) },
            { FurnitureType.GarbageBin, new FurnitureShape(2, 1, 3.13f) },
            { FurnitureType.HumanCrate, new FurnitureShape(2, 1, 2.41f) },
            { FurnitureType.HumanShelfes, new FurnitureShape(2, 1, 3.47f) },
            // Нижний ряд рисунка — только боковая тумба, и её закрывает холодильник
            { FurnitureType.Kitchen, new FurnitureShape(6, 1, 3.72f, 1) },
            { FurnitureType.KitchenStove, new FurnitureShape(2, 1, 2.66f) },
            { FurnitureType.OfficeBookshelf1, new FurnitureShape(3, 1, 4.09f) },
            { FurnitureType.OfficeBookshelf2, new FurnitureShape(3, 1, 4.09f) },
            { FurnitureType.OfficeTable1, new FurnitureShape(3, 1, 2.28f) },
            { FurnitureType.OfficeTable2, new FurnitureShape(3, 1, 2.25f) },
            { FurnitureType.OfficeTable3, new FurnitureShape(3, 1, 2.34f) },
            { FurnitureType.OfficeTable4, new FurnitureShape(2, 3, 3.81f) },
            { FurnitureType.OfficeTable5, new FurnitureShape(2, 3, 3.81f) },
            { FurnitureType.PowerPole, new FurnitureShape(2, 2, 14.78f) },
            { FurnitureType.RegularTree, new FurnitureShape(2, 2, 14.2f) },
            { FurnitureType.RoadSign, new FurnitureShape(1, 1, 3.25f) },
            { FurnitureType.Shower, new FurnitureShape(3, 2, 5.66f) },
            { FurnitureType.Sink, new FurnitureShape(1, 1, 2.66f) },
            { FurnitureType.Toilet, new FurnitureShape(2, 1, 1.94f) },
            { FurnitureType.SofaFront, new FurnitureShape(4, 2, 2.75f) },
            { FurnitureType.SofaSide1, new FurnitureShape(2, 4, 4.41f) },
            { FurnitureType.SofaSide2, new FurnitureShape(2, 4, 4.41f) },
            { FurnitureType.TableDining, new FurnitureShape(3, 2, 2.84f) },
            { FurnitureType.TableSmall, new FurnitureShape(2, 2, 2.84f) },
            { FurnitureType.TvTable, new FurnitureShape(4, 1, 3.34f) },
            { FurnitureType.TvTableBack, new FurnitureShape(4, 2, 3.28f) },
            { FurnitureType.Wardrobe, new FurnitureShape(4, 1, 4.72f) },
            { FurnitureType.Door, new FurnitureShape(2, 1, 4f) },
            { FurnitureType.Lamppost, new FurnitureShape(1, 1, 5.94f) },
            { FurnitureType.FloorLamp, new FurnitureShape(1, 1, 2.88f) },
            { FurnitureType.Bed, new FurnitureShape(2, 4, 5.06f) },
            { FurnitureType.BedDouble, new FurnitureShape(4, 4, 5.06f) },
            { FurnitureType.WashingMachine, new FurnitureShape(2, 1, 2.69f) },
            { FurnitureType.Bench, new FurnitureShape(3, 1, 2.31f) },
            { FurnitureType.Barrel, new FurnitureShape(2, 1, 2.31f) },
            { FurnitureType.Woodpile, new FurnitureShape(3, 1, 2.5f) },
            { FurnitureType.DogHouse, new FurnitureShape(3, 2, 2.88f) },
            { FurnitureType.Clothesline, new FurnitureShape(5, 1, 3.81f) },
            { FurnitureType.VegetableBed, new FurnitureShape(3, 2, 2.88f) },
            { FurnitureType.FlowerBed, new FurnitureShape(3, 1, 1.75f) },
            { FurnitureType.Mailbox, new FurnitureShape(1, 1, 2.25f) },
            { FurnitureType.CarSedan, new FurnitureShape(9, 3, 6f) },
            { FurnitureType.CarHatchback, new FurnitureShape(9, 3, 6f) },
            { FurnitureType.Swing, new FurnitureShape(6, 3, 6.94f) },
            { FurnitureType.Slide, new FurnitureShape(8, 2, 5.38f) },
            { FurnitureType.Sandbox, new FurnitureShape(5, 4, 6.69f) },
            { FurnitureType.ClimbingArch, new FurnitureShape(7, 2, 4.56f) },
            { FurnitureType.CarpetRack, new FurnitureShape(6, 1, 3.88f) },
            { FurnitureType.BusStop, new FurnitureShape(7, 3, 7.25f) },
            { FurnitureType.BusStopBack, new FurnitureShape(7, 3, 8.06f) },
            { FurnitureType.BusStopSide, new FurnitureShape(4, 5, 10.12f) },
            { FurnitureType.Kiosk, new FurnitureShape(7, 4, 9.56f) },
            { FurnitureType.GarageGate, new FurnitureShape(5, 1, 4f) },
            { FurnitureType.TransformerDoor, new FurnitureShape(2, 1, 4f) },
            { FurnitureType.TransformerCabinet, new FurnitureShape(3, 2, 5.6f) },
            { FurnitureType.ShopDoor, new FurnitureShape(2, 1, 4f) },
            { FurnitureType.ShopShelf, new FurnitureShape(3, 1, 4.88f) },
            { FurnitureType.ShopCounter, new FurnitureShape(4, 1, 3.82f) },
            { FurnitureType.ShopFridge, new FurnitureShape(4, 2, 4.13f) },
            { FurnitureType.ShopCooler, new FurnitureShape(2, 1, 5.19f) },
            { FurnitureType.ShedDoor, new FurnitureShape(2, 1, 4f) },
            { FurnitureType.Birch, new FurnitureShape(1, 1, 17.6f) },
            { FurnitureType.YoungTree, new FurnitureShape(1, 1, 8.6f) },
            { FurnitureType.FlowerStrip, new FurnitureShape(3, 1, 2.5f) },
            { FurnitureType.Tyres, new FurnitureShape(6, 1, 1.6f) },
            { FurnitureType.TyreBed, new FurnitureShape(2, 1, 2.2f) },
            { FurnitureType.Boards, new FurnitureShape(4, 1, 1.7f) },
            { FurnitureType.Stump, new FurnitureShape(1, 1, 1.2f) },
            { FurnitureType.SchoolDesk, new FurnitureShape(3, 2, 2.97f) },
            { FurnitureType.CoatRack, new FurnitureShape(4, 1, 4.25f) },
            { FurnitureType.CanteenTable, new FurnitureShape(4, 3, 3.78f) },
            { FurnitureType.GymBench, new FurnitureShape(4, 1, 1.28f) },
            { FurnitureType.KidsTable, new FurnitureShape(3, 3, 3.34f) },
            { FurnitureType.KidsCots, new FurnitureShape(3, 3, 3.78f) },
            { FurnitureType.KidsLockers, new FurnitureShape(3, 1, 3.78f) },
            { FurnitureType.ToyShelf, new FurnitureShape(3, 1, 2.66f) },
            { FurnitureType.ShadePavilion, new FurnitureShape(10, 4, 8.06f) },
            { FurnitureType.GoalFar, new FurnitureShape(7, 2, 5.56f) },
            { FurnitureType.GoalNear, new FurnitureShape(7, 2, 5.56f) },
            { FurnitureType.ChinUpBars, new FurnitureShape(7, 1, 4.56f) },
            { FurnitureType.Armchair, new FurnitureShape(2, 2, 2.75f) },
            { FurnitureType.ArmchairSide, new FurnitureShape(2, 2, 2.91f) },
            { FurnitureType.Commode, new FurnitureShape(2, 1, 3f) },
            { FurnitureType.ComputerDesk, new FurnitureShape(3, 1, 2.69f) },
            { FurnitureType.MicrowaveCabinet, new FurnitureShape(2, 1, 3f) },
            { FurnitureType.Crib, new FurnitureShape(3, 2, 3.03f) },
            { FurnitureType.Hallway, new FurnitureShape(3, 1, 4.72f) },
            { FurnitureType.ShoeBench, new FurnitureShape(2, 1, 1.75f) },
            { FurnitureType.WardrobeSide, new FurnitureShape(1, 3, 6.69f) },
            { FurnitureType.WallUnit, new FurnitureShape(5, 1, 3.44f) },
            { FurnitureType.CommodeSide, new FurnitureShape(1, 2, 3.47f) },
            { FurnitureType.CarpetClassic, new FurnitureShape(4, 3, 3f) },
            { FurnitureType.CarpetModern, new FurnitureShape(4, 3, 2.97f) },
            { FurnitureType.BathMat, new FurnitureShape(2, 1, 0.97f) },
            { FurnitureType.Bicycle, new FurnitureShape(3, 1, 2.38f) },
            { FurnitureType.CoffeeTable, new FurnitureShape(2, 1, 1.84f) },
            { FurnitureType.Ficus, new FurnitureShape(1, 1, 2.53f) },
            { FurnitureType.Sansevieria, new FurnitureShape(1, 1, 2.22f) },
            { FurnitureType.Boxes, new FurnitureShape(2, 1, 2.28f) }
        };

        // Лежит на полу: по нему ходят
        public static bool IsFlat(FurnitureType type) {
            return type is FurnitureType.Carpet or FurnitureType.CarpetClassic or FurnitureType.CarpetModern or FurnitureType.BathMat;
        }

        // По номеру: спрашивают миллионы раз за одну клетку города
        private static readonly FurnitureShape[] ByNumber = GetByNumber();

        private static FurnitureShape[] GetByNumber() {
            // Номера идут с пропусками, поэтому длина по наибольшему, а не по количеству
            FurnitureShape[] shapes = new FurnitureShape[(int)Shapes.Keys.Max() + 1];
            foreach ((FurnitureType type, FurnitureShape shape) in Shapes) {
                shapes[(int)type] = shape;
            }

            return shapes;
        }

        public static FurnitureShape Get(FurnitureType type) {
            return ByNumber[(int)type] is { } shape ? shape : throw new ArgumentOutOfRangeException(nameof(type), type, null);
        }
    }

    // Значения сохранены в конфиге: новые добавлять только в конец
    public enum FurnitureType {
        Bath,
        Bookshelf,
        Bush,
        Carpet,
        ChairFront,
        ChairSide,
        ClothesHanger,
        Door,
        Drawer,
        Fridge,
        GarageTable,
        GarbageContainer,
        GarbageBin,
        HumanCrate,
        HumanShelfes,
        Kitchen,
        KitchenStove,
        OfficeBookshelf1,
        OfficeBookshelf2,
        OfficeTable1,
        OfficeTable2,
        OfficeTable3,
        OfficeTable4,
        OfficeTable5,
        PowerPole,
        RegularTree,
        RoadSign,
        Shower,
        Sink,
        Toilet,
        SofaFront,
        SofaSide1,
        SofaSide2,
        TableDining,
        TableSmall,
        TvTable,
        TvTableBack,
        Wardrobe,
        Lamppost,
        FloorLamp,
        Bed,
        BedDouble,
        WashingMachine,
        Bench,
        Barrel,
        Woodpile,
        DogHouse,
        Clothesline,
        VegetableBed,
        FlowerBed,
        Mailbox,
        CarSedan,
        CarHatchback,
        Swing,
        Slide,
        Sandbox,
        ClimbingArch,
        CarpetRack,
        BusStop,
        BusStopBack,
        BusStopSide,
        Kiosk,
        GarageGate,
        TransformerDoor,
        TransformerCabinet,
        ShopDoor,
        ShopShelf,
        ShopCounter,
        ShopFridge,
        ShopCooler,
        ShedDoor,
        Birch,
        YoungTree,
        FlowerStrip,
        Tyres,
        TyreBed,
        Boards,
        Stump,
        SchoolDesk,
        CoatRack,
        CanteenTable,
        GymBench,
        KidsTable,
        KidsCots,
        KidsLockers,
        ToyShelf,
        ShadePavilion,
        GoalFar,
        GoalNear,
        ChinUpBars,
        // Обстановка квартир: номера заданы явно
        Armchair = 200,
        ArmchairSide,
        Commode,
        ComputerDesk,
        MicrowaveCabinet,
        Crib,
        Hallway,
        ShoeBench,
        WardrobeSide,
        WallUnit,
        CommodeSide,
        CarpetClassic,
        CarpetModern,
        BathMat,
        Bicycle,
        CoffeeTable,
        Ficus,
        Sansevieria,
        Boxes
    }
}
