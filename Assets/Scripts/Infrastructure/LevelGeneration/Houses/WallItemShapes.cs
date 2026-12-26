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

        public Rect GetArea(int x) => new(x, Bottom, Width, Height);
    }

    public static class WallItemShapes {
        private static readonly Dictionary<WallItemType, WallItemShape> Shapes = new() {
            { WallItemType.KitchenCabinet, new WallItemShape(2, 2.6f, 2.06f) },
            { WallItemType.KitchenCabinetNarrow, new WallItemShape(1, 2.6f, 2.06f) },
            { WallItemType.KitchenHood, new WallItemShape(2, 2.75f, 2.44f) },
            { WallItemType.ShelfBooks, new WallItemShape(2, 2.7f, 1.75f) },
            { WallItemType.ShelfPlants, new WallItemShape(2, 2.7f, 1.75f) },
            { WallItemType.ShelfDishes, new WallItemShape(2, 2.8f, 1.5f) },
            { WallItemType.ShelfJars, new WallItemShape(2, 2.8f, 1.5f) },
            { WallItemType.PictureLandscape, new WallItemShape(2, 2.7f, 1.5f) },
            { WallItemType.PictureFlowers, new WallItemShape(1, 2.75f, 1.44f) },
            { WallItemType.PictureAbstract, new WallItemShape(2, 2.7f, 1.5f) },
            { WallItemType.Photos, new WallItemShape(2, 2.7f, 1.5f) },
            { WallItemType.Map, new WallItemShape(2, 2.7f, 1.5f) },
            { WallItemType.Clock, new WallItemShape(1, 3.6f, 1.06f) },
            { WallItemType.Mirror, new WallItemShape(1, 2.1f, 1.63f) },
            { WallItemType.BathroomShelf, new WallItemShape(2, 2.2f, 1.94f) },
            { WallItemType.ToolBoard, new WallItemShape(3, 2.3f, 2.06f) },
            { WallItemType.Conditioner, new WallItemShape(2, 4.95f, 1f) },
            { WallItemType.ConditionerOutdoor, new WallItemShape(2, 1.9f, 1.94f) }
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
        PictureAbstract,
        Photos,
        Map,
        Clock,
        Mirror,
        BathroomShelf,
        ToolBoard,
        Conditioner,
        ConditionerOutdoor
    }
}
