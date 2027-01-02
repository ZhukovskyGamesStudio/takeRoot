using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    // Погреб частного дома: люк в полу кухни, кладовой или прихожей, где нашлось свободное место, и приставная лестница
    public class CellarPlanner {
        private const int MinWidth = 7, MaxWidth = 8, MinDepth = 5, MaxDepth = 6;

        // Перед дверью крышка люка мешала бы ходить
        private const int DoorGap = 2, StoveGap = 2;

        private static readonly Vector2Int[] Neighbours = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };
        private static readonly RoomType[] Rooms = { RoomType.Pantry, RoomType.Kitchen, RoomType.Hall };
        private static readonly FurnitureType[] Things = { FurnitureType.Boxes, FurnitureType.HumanCrate, FurnitureType.Barrel, FurnitureType.BasementJunk };

        private readonly HousePlan _house;
        private readonly Random _random;

        public CellarPlanner(HousePlan house, Random random) {
            _house = house;
            _random = random;
        }

        // Мебель уже стоит, и двигать её ради люка нельзя: нет места — нет и погреба
        public bool TryAdd() {
            foreach (RoomType type in Rooms) {
                foreach (RoomPlan room in _house.Rooms.Where(r => r.Type == type)) {
                    foreach (Vector2Int place in room.Cells.OrderBy(c => c.x).ThenBy(c => c.y).ToList().OrderBy(_ => _random.Next())) {
                        StairsPlan ladder = new() { Area = new RectInt(place, StairsPlan.LadderSize), IsRisingRight = _random.Chance(0.5f), IsLadder = true };
                        if (IsFree(room, ladder) && FindCellar(ladder) is { } area) {
                            Build(ladder, area);
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        private bool IsFree(RoomPlan room, StairsPlan ladder) {
            List<FurniturePlan> items = _house.Furniture.Where(f => room.Cells.Contains(f.Footprint.position)).ToList();
            HashSet<Vector2Int> free = new(room.Cells);
            foreach (FurniturePlan item in items) {
                free.ExceptWith(item.Footprint.GetCells());
            }

            foreach (StairsPlan flight in _house.Stairs) {
                free.ExceptWith(flight.Area.GetCells());
            }

            if (!free.Contains(ladder.Top) || !ladder.Area.GetCells().All(free.Contains) || items.Any(f => IsNear(f, ladder.Area)) || _house.Furniture.Any(f => f.Drawn.Overlaps(ladder.Area))) {
                return false;
            }

            // У дальней стены батареи и навесное
            if (!room.Cells.Contains(ladder.Area.position + Vector2Int.up * StairsPlan.LadderSize.y) || !room.Cells.Contains(ladder.Area.max - Vector2Int.right)) {
                return false;
            }

            RectInt around = new(ladder.Area.position - Vector2Int.one * DoorGap, ladder.Area.size + Vector2Int.one * (2 * DoorGap));
            if (_house.Passages.Any(p => p.Area.Overlaps(around)) || _house.Stairs.Any(s => s.Area.Overlaps(around))) {
                return false;
            }

            free.ExceptWith(ladder.Area.GetCells());
            return IsWhole(free);
        }

        // Люк не лежит прямо перед плитой или шкафом
        private static bool IsNear(FurniturePlan item, RectInt hatch) {
            RectInt body = item.Footprint;
            // У плиты стоят и открывают духовку
            return item.Type == FurnitureType.KitchenStove
                ? new RectInt(body.position - Vector2Int.one * StoveGap, body.size + Vector2Int.one * (2 * StoveGap)).Overlaps(hatch)
                : new RectInt(body.position + Vector2Int.down, body.size + Vector2Int.up).Overlaps(hatch);
        }

        private static bool IsWhole(HashSet<Vector2Int> cells) {
            HashSet<Vector2Int> left = new(cells);
            Queue<Vector2Int> queue = new();
            queue.Enqueue(left.First());
            left.Remove(queue.Peek());
            while (queue.Count > 0) {
                Vector2Int cell = queue.Dequeue();
                foreach (Vector2Int next in Neighbours.Select(n => cell + n).Where(left.Remove)) {
                    queue.Enqueue(next);
                }
            }

            return left.Count == 0;
        }

        // Лестница прислонена к дальней стене погреба, а он целиком под самим домом, без мастерской
        private RectInt? FindCellar(StairsPlan ladder) {
            RectInt house = _house.GetBlocks()[0];
            int width = _random.Range(MinWidth, MaxWidth), depth = _random.Range(MinDepth, MaxDepth), y = ladder.Area.yMax - depth;
            if (y <= house.yMin) {
                return null;
            }

            List<int> places = Enumerable.Range(house.xMin + 1, Mathf.Max(0, house.width - width - 1))
                .Where(x => x <= ladder.Area.xMin && x + width >= ladder.Area.xMax && ladder.Foot.x >= x && ladder.Foot.x < x + width).ToList();
            // Лестница по возможности в углу, лицом внутрь: иначе у дальней стены не останется места под стеллаж
            List<int> corners = places.Where(x => ladder.IsRisingRight ? x + width == ladder.Area.xMax : x == ladder.Area.xMin).ToList();
            return places.Count == 0 ? null : new RectInt(_random.Pick(corners.Count > 0 ? corners : places), y, width, depth);
        }

        private void Build(StairsPlan ladder, RectInt area) {
            HousePlan cellar = new() { IsBasement = true, Size = _house.Size, Scheme = _house.Scheme, Household = _house.Household };
            RoomPlan room = new(RoomType.Cellar, new[] { area }) { Household = _house.Household };
            cellar.Rooms.Add(room);
            cellar.Stairs.Add(ladder);
            cellar.BuildWalls();
            _house.Basement = cellar;
            _house.StairsBelow.Add(ladder);
            Furnish(cellar, room);
            new BasementLampsPlacer(cellar).PlaceAll();
        }

        // Соленья на стеллаже, картошка в ларе
        private void Furnish(HousePlan cellar, RoomPlan room) {
            FurniturePlacer placer = new(cellar, _random);
            placer.TryPlace(room, FurnitureSets.AtBackWall(FurnitureType.BasementShelf));
            FurnitureGroup bin = FurnitureSets.AtSideWall(FurnitureType.PotatoBin);
            if (!placer.TryPlace(room, bin)) {
                placer.TryPlace(room, bin.Mirror());
            }

            FurnitureGroup thing = FurnitureSets.AtSideWall(_random.Pick(Things));
            if (!placer.TryPlace(room, thing)) {
                placer.TryPlace(room, thing.Mirror());
            }
        }
    }
}