using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Комнаты одного хозяина, вырезанные из этажа: квартира, магазин или подъезд секции
    public class HousePart {
        // Номер квартиры, у магазина ниже нуля, 0 — подъезд
        public int Flat;
        public int Section;

        // Эти комнаты со своими стенами, проёмами и всем, что в них стоит и висит. Сами вещи те же, что в плане этажа
        public readonly HousePlan Plan;

        // Дверь на площадку, а у магазина на улицу
        public PassagePlan Entrance;

        private readonly HashSet<Vector2Int> _open = new();
        private int _itemsBefore;

        private HousePart(HousePlan storey, IReadOnlyCollection<RoomPlan> rooms) {
            Plan = new HousePlan { Size = storey.Size, Scheme = storey.Scheme, HasGas = storey.HasGas, Entrances = storey.Entrances };
            Plan.Rooms.AddRange(rooms);
            foreach (RoomPlan room in rooms) {
                foreach (Vector2Int wall in GetBorder(room)) {
                    if (storey.Walls.Contains(wall) && Plan.Walls.Add(wall)) {
                        _open.Add(wall);
                    }
                }
            }
        }

        // Стены и проёмы, где можно вести провод или трубу
        public bool IsOpen(Vector2Int cell) => _open.Contains(cell);

        // Комнаты каждой группы становятся отдельной частью
        public static List<HousePart> Cut(HousePlan storey, IEnumerable<IReadOnlyCollection<RoomPlan>> groups) {
            List<HousePart> parts = groups.Select(g => new HousePart(storey, g)).ToList();
            Dictionary<Vector2Int, HousePart> owners = new();
            foreach (HousePart part in parts) {
                foreach (RoomPlan room in part.Plan.Rooms) {
                    foreach (Vector2Int cell in room.Cells) {
                        owners[cell] = part;
                    }
                }
            }

            foreach (PassagePlan passage in storey.Passages) {
                foreach (HousePart part in GetSides(passage).Select(owners.GetValueOrDefault).Where(p => p != null).Distinct()) {
                    part.Plan.Passages.Add(passage);
                    part._open.UnionWith(passage.Area.GetCells());
                }
            }

            foreach (WindowPlan window in storey.Windows) {
                Owner(window.Position + Vector2Int.down)?.Windows.Add(window);
                Owner(window.Position + Vector2Int.up)?.Windows.Add(window);
            }

            foreach (FurniturePlan item in storey.Furniture) {
                Owner(item.Footprint.position)?.Furniture.Add(item);
            }

            foreach (Vector2Int lamp in storey.CeilingLamps) {
                Owner(lamp)?.CeilingLamps.Add(lamp);
            }

            foreach (WallItemPlan item in storey.WallItems) {
                Owner(item.Position + Vector2Int.down)?.WallItems.Add(item);
            }

            foreach (StairsPlan stairs in storey.Stairs) {
                Owner(stairs.Area.position)?.Stairs.Add(stairs);
            }

            foreach (StairsPlan stairs in storey.StairsBelow) {
                Owner(stairs.Area.position)?.StairsBelow.Add(stairs);
            }

            parts.ForEach(p => p._itemsBefore = p.Plan.WallItems.Count);
            return parts;

            HousePlan Owner(Vector2Int cell) => owners.GetValueOrDefault(cell)?.Plan;
        }

        // То, что повесили здесь, висит и на плане этажа
        public void ReturnItems(HousePlan storey) {
            storey.WallItems.AddRange(Plan.WallItems.Skip(_itemsBefore));
            _itemsBefore = Plan.WallItems.Count;
        }

        public static bool IsBeside(PassagePlan passage, RoomPlan room) => GetSides(passage).Any(room.Cells.Contains);

        // Проём соединяет то, что перед ним и за ним, а не сбоку
        private static IEnumerable<Vector2Int> GetSides(PassagePlan passage) {
            Vector2Int side = passage.Area.width >= passage.Area.height ? Vector2Int.up : Vector2Int.right;
            foreach (Vector2Int cell in passage.Area.GetCells()) {
                yield return cell + side;
                yield return cell - side;
            }
        }

        // Клетки вплотную к комнате. У прямоугольной они только по краю
        private static IEnumerable<Vector2Int> GetBorder(RoomPlan room) {
            RectInt bounds = room.Bounds, outer = new(bounds.position - Vector2Int.one, bounds.size + Vector2Int.one * 2);
            bool isRect = room.Cells.Count == bounds.width * bounds.height;
            foreach (Vector2Int cell in outer.GetCells()) {
                if (room.Cells.Contains(cell)) {
                    continue;
                }

                if (isRect) {
                    yield return cell;
                    continue;
                }

                for (int i = 0; i < 9; i++) {
                    if (room.Cells.Contains(cell + new Vector2Int(i % 3 - 1, i / 3 - 1))) {
                        yield return cell;
                        break;
                    }
                }
            }
        }
    }
}
