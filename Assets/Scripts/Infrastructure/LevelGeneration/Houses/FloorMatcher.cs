using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Подходит ли пол к обоям и мебели комнаты. Обои и мебель к этому времени уже выбраны
    public class FloorMatcher {
        // Насколько близкие цвета сливаются: яркость и оттенок по шкале 0–255
        private const float WallBrightness = 25f, WallHue = 9f, FurnitureBrightness = 20f, FurnitureHue = 10f;

        // Серо-чёрная мебель на сером полу сливается и при заметной разнице яркости
        private const float GreyHue = 7f, DarkGrey = 125f, PaleGrey = 160f;

        // Белая сантехника и техника на светлой плитке — обычное дело
        private static readonly HashSet<FurnitureType> Enamel = new() {
            FurnitureType.Bath, FurnitureType.Shower, FurnitureType.Sink, FurnitureType.Toilet, FurnitureType.WashingMachine, FurnitureType.Fridge, FurnitureType.KitchenStove
        };

        private readonly RoomColors _colors;
        private readonly Func<RoomPlan, Wallpaper> _getWallpaper;
        private readonly Func<RoomPlan, Apron> _getApron;
        private readonly Func<RoomPlan, HouseStyle> _getStyle;
        private readonly Dictionary<RoomPlan, List<FurniturePlan>> _furniture = new();

        public FloorMatcher(HousePlan house, RoomColors colors, Func<RoomPlan, Wallpaper> getWallpaper, Func<RoomPlan, Apron> getApron, Func<RoomPlan, HouseStyle> getStyle) {
            _colors = colors;
            _getWallpaper = getWallpaper;
            _getApron = getApron;
            _getStyle = getStyle;
            foreach (HousePlan storey in house.AllStoreys) {
                foreach (RoomPlan room in storey.Rooms) {
                    _furniture[room] = storey.Furniture.Where(f => !Enamel.Contains(f.Type) && room.Cells.Contains(f.Footprint.position)).ToList();
                }
            }
        }

        // 0 — ничего не сливается. Единица за стены или фартук и до единицы за мебель: какая её доля одного цвета с полом
        public float GetClash(FloorType floor, RoomPlan room) {
            if (!_colors.Floors.TryGetValue(floor, out Color floorColor)) {
                return 0f;
            }

            Wallpaper wallpaper = _getWallpaper(room);
            bool isLikeWall = wallpaper != null && _colors.Wallpapers.TryGetValue(wallpaper, out Color wall) && IsNear(floorColor, wall, WallBrightness, WallHue);
            Apron apron = _getApron(room);
            isLikeWall |= apron != null && apron.ClashingFloors.Contains(floor);
            HouseStyle style = _getStyle(room);
            int all = 0, similar = 0;
            foreach (FurniturePlan item in _furniture[room]) {
                Sprite sprite = style.GetFurniture(item.Type);
                if (sprite != null ? !_colors.Furniture.TryGetValue(sprite, out FurnitureColors colors) : !_colors.PlainFurniture.TryGetValue(item.Type, out colors)) {
                    continue;
                }

                int size = item.Footprint.width * item.Footprint.height;
                all += size;
                if (colors.Parts.Any(c => IsNear(floorColor, c, FurnitureBrightness, FurnitureHue) || IsGreyOnGrey(floorColor, c))) {
                    similar += size;
                }
            }

            return (isLikeWall ? 1f : 0f) + (all == 0 ? 0f : (float)similar / all);
        }

        private static bool IsNear(Color a, Color b, float brightness, float hue) {
            return Mathf.Abs(GetBrightness(a) - GetBrightness(b)) < brightness && Vector2.Distance(GetHue(a), GetHue(b)) < hue;
        }

        private static bool IsGreyOnGrey(Color floor, Color item) {
            return GetHue(floor).magnitude < GreyHue && GetHue(item).magnitude < GreyHue && GetBrightness(floor) < PaleGrey && GetBrightness(item) < DarkGrey;
        }

        private static float GetBrightness(Color color) => 255f * (0.299f * color.r + 0.587f * color.g + 0.114f * color.b);

        // Сколько в цвете синего и красного сверх серого
        private static Vector2 GetHue(Color color) {
            float grey = GetBrightness(color);
            return new Vector2((color.b * 255f - grey) * 0.564f, (color.r * 255f - grey) * 0.713f);
        }
    }
}
