using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Предметы, которые имеют смысл только вместе: стол со стульями, диван напротив телевизора, кухонный гарнитур
    public class FurnitureGroup {
        public readonly List<FurniturePlan> Items = new();

        // Клетки перед предметами, которые нельзя заставлять: иначе к ним не подойти
        public readonly List<Vector2Int> ClearCells = new();

        public FurnitureGroup Add(FurnitureType type, int x = 0, int y = 0, Side wall = Side.None, bool isMirrored = false) {
            Items.Add(new FurniturePlan { Type = type, Position = new Vector2Int(x, y), Wall = wall, IsMirrored = isMirrored });
            return this;
        }

        public FurnitureGroup KeepClear(int x, int y, int width = 1, int height = 1) {
            ClearCells.AddRange(new RectInt(x, y, width, height).GetCells());
            return this;
        }

        public FurnitureGroup Mirror() {
            int width = Items.Max(i => i.Footprint.xMax);
            FurnitureGroup mirrored = new();
            foreach (FurniturePlan item in Items) {
                Side wall = item.Wall switch {
                    Side.West => Side.East,
                    Side.East => Side.West,
                    _ => item.Wall
                };
                // Спереди предметы симметричны, отражать нужно только нарисованные сбоку
                bool isSideView = item.Wall is Side.West or Side.East || item.IsMirrored || 
                                  item.Type is FurnitureType.ChairSide or FurnitureType.Kitchen or FurnitureType.Drawer;
                // На ящиках номера квартир, в отражении их не прочесть
                isSideView &= item.Type != FurnitureType.MailboxesFloor;
                mirrored.Add(item.Type, width - item.Footprint.xMax, item.Position.y, wall, isSideView && !item.IsMirrored);
            }

            mirrored.ClearCells.AddRange(ClearCells.Select(c => new Vector2Int(width - 1 - c.x, c.y)));
            return mirrored;
        }
    }
}
