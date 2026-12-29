using System;
using System.Collections.Generic;
using UnityEngine;

namespace LevelGeneration {
    // Сколько места предмет занимает на стене. Всё в клетках, высота от пола
    public class WallItemShape {
        public readonly int Width;
        public readonly float Bottom, Height;

        public WallItemShape(int width, float bottom, float height) {
            Width = width;
            Bottom = bottom;
            Height = height;
        }

        // У самого пола: видно и на срезанной стене
        public bool IsLow => Bottom + Height <= 0.7f;

        public Rect GetArea(int x) => new(x, Bottom, Width, Height);
    }

    public static class WallItemShapes {
        private static readonly Dictionary<WallItemType, WallItemShape> Shapes = new() {
            { WallItemType.KitchenCabinet, new WallItemShape(2, 2.6f, 2.19f) },
            { WallItemType.KitchenCabinetNarrow, new WallItemShape(1, 2.6f, 2.19f) },
            { WallItemType.KitchenHood, new WallItemShape(2, 2.6f, 3.34f) },
            { WallItemType.ShelfBooks, new WallItemShape(2, 2.7f, 1.81f) },
            { WallItemType.ShelfPlants, new WallItemShape(2, 2.7f, 1.81f) },
            { WallItemType.ShelfDishes, new WallItemShape(2, 2.8f, 1.56f) },
            { WallItemType.ShelfJars, new WallItemShape(2, 2.8f, 1.56f) },
            { WallItemType.PictureLandscape, new WallItemShape(2, 2.7f, 1.5f) },
            { WallItemType.PictureFlowers, new WallItemShape(1, 2.75f, 1.44f) },
            { WallItemType.WallRug, new WallItemShape(2, 2.7f, 1.5f) },
            { WallItemType.Photos, new WallItemShape(2, 2.7f, 1.5f) },
            { WallItemType.Map, new WallItemShape(2, 2.7f, 1.5f) },
            { WallItemType.Clock, new WallItemShape(1, 3.6f, 1.06f) },
            { WallItemType.Mirror, new WallItemShape(1, 2.1f, 1.63f) },
            { WallItemType.BathroomShelf, new WallItemShape(2, 2.2f, 2f) },
            { WallItemType.ToolBoard, new WallItemShape(3, 2.3f, 2.06f) },
            { WallItemType.Conditioner, new WallItemShape(2, 4.95f, 1.06f) },
            { WallItemType.ConditionerOutdoor, new WallItemShape(2, 1.9f, 2.06f) },
            { WallItemType.SchoolBoard, new WallItemShape(6, 1.9f, 2.38f) },
            { WallItemType.WallBars, new WallItemShape(2, 0.1f, 5.06f) },
            { WallItemType.BasketballHoop, new WallItemShape(3, 3.4f, 2.75f) },
            { WallItemType.LiftDoors, new WallItemShape(3, 0f, 4.6f) },
            { WallItemType.Radiator, new WallItemShape(3, 0f, 1.5f) },
            { WallItemType.Mailboxes, new WallItemShape(3, 2.2f, 1.91f) },
            { WallItemType.CoatWall, new WallItemShape(2, 1.75f, 2.84f) },
            { WallItemType.Socket, new WallItemShape(1, 0.1f, 0.38f) },
            { WallItemType.BigSocket, new WallItemShape(1, 0.1f, 0.5f) },
            { WallItemType.ElectricPanel, new WallItemShape(1, 2.6f, 1.1f) },
            { WallItemType.ElectricMeter, new WallItemShape(1, 2.1f, 3.6f) },
            { WallItemType.ElectricMeterInGround, new WallItemShape(1, 0.1f, 3.4f) },
            { WallItemType.Boiler, new WallItemShape(1, 2.6f, 2.19f) },
            { WallItemType.MainBoard, new WallItemShape(2, 0.3f, 4f) },
            { WallItemType.FloorBoard, new WallItemShape(2, 1.75f, 2.4f) },
            { WallItemType.HeatNode, new WallItemShape(3, 0f, 3f) },
            { WallItemType.TowelRail, new WallItemShape(1, 1.47f, 2f) },
            { WallItemType.GasMeter, new WallItemShape(1, 2.38f, 1.6f) },
            { WallItemType.TelecomBox, new WallItemShape(1, 2.81f, 1.34f) },
            { WallItemType.HydrantSign, new WallItemShape(1, 3.2f, 0.7f) },
            { WallItemType.BasementLamp, new WallItemShape(1, 3.9f, 0.9f) },
            { WallItemType.WallRouter, new WallItemShape(1, 4.72f, 0.75f) },
            { WallItemType.FloorTelecomBox, new WallItemShape(1, 4.06f, 0.72f) }
        };

        public static WallItemShape Get(WallItemType type) {
            return Shapes.TryGetValue(type, out WallItemShape shape) ? shape : throw new ArgumentOutOfRangeException(nameof(type), type, null);
        }
    }

    // Значения сохранены в конфиге: новые добавлять только в конец
    public enum WallItemType {
        KitchenCabinet,
        KitchenCabinetNarrow,
        KitchenHood,
        ShelfBooks,
        ShelfPlants,
        ShelfDishes,
        ShelfJars,
        PictureLandscape,
        PictureFlowers,
        WallRug,
        Photos,
        Map,
        Clock,
        Mirror,
        BathroomShelf,
        ToolBoard,
        Conditioner,
        ConditionerOutdoor,
        SchoolBoard,
        WallBars,
        BasketballHoop,
        LiftDoors,
        // Обстановка квартир и подъездов: номера заданы явно
        Radiator = 200,
        Mailboxes,
        CoatWall,
        Socket,
        BigSocket,
        ElectricPanel,
        ElectricMeter,

        // Кабель приходит снизу, из-под земли
        ElectricMeterInGround,

        // Настенный газовый котёл частного дома
        Boiler,

        // Коммуникации: номера заданы явно
        MainBoard = 300,
        FloorBoard,
        HeatNode,
        TowelRail,
        GasMeter,
        TelecomBox,

        // Табличка на фасаде: где искать гидрант
        HydrantSign,

        // Подвал и связь: светильник в сетке, роутер квартиры, коробка на этаже
        BasementLamp,
        WallRouter,
        FloorTelecomBox
    }
}
