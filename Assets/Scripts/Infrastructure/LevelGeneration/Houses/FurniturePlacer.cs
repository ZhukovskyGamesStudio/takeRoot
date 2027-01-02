using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    // Ищет в комнате место для группы предметов: у нужной стены, не загораживая двери, проходы и другие предметы
    public class FurniturePlacer {
        // На столько рисунок может подняться над стеной, если за ней другая комната: выше он закрыл бы её пол
        private const float MaxHeightOverWall = 1.5f;

        // В подвале за стеной пустой пол прохода, и стеллаж может закрыть его чуть больше
        private const float MaxHeightOverBasementWall = 2.1f;

        // Рисунок, который закрывает меньше половины клетки, на вид её не занимает
        private const float VisibleOverlap = 0.45f;
        private const int PassageClearDepth = 2, EntranceClearDepth = 3, BalconyClearDepth = 4, BedClearDepth = 3;

        // Выше человека: шкафы, холодильник
        private const float TallHeight = 4f;

        private static readonly Vector2Int[] Neighbours = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };

        private readonly HousePlan _plan;
        private readonly Random _random;
        private readonly WindowPlacer _windows;
        private readonly HashSet<Vector2Int> _occupied = new();
        private readonly HashSet<Vector2Int> _hidden = new();
        private readonly HashSet<Vector2Int> _clear = new();
        private readonly HashSet<Vector2Int> _carpets = new();
        private readonly HashSet<Vector2Int> _passages = new();
        private readonly HashSet<Vector2Int> _doorways = new();

        public FurniturePlacer(HousePlan plan, Random random) {
            _plan = plan;
            _random = random;
            _windows = new WindowPlacer(plan);
            foreach (PassagePlan passage in plan.Passages) {
                _clear.UnionWith(GetCellsNearPassage(passage, GetClearDepth(passage)).Where(c => plan.GetRoom(c) is { } room && (room.Type != RoomType.Toilet || IsNextTo(passage, c))));
                _passages.UnionWith(passage.Area.GetCells());
                // Кровать поперёк входа выглядит так, будто ею заткнули дверь
                _doorways.UnionWith(GetCellsNearPassage(passage, BedClearDepth));
            }

            foreach (StairsPlan flight in plan.AllStairs) {
                RectInt stairs = flight.Area;
                _occupied.UnionWith(stairs.GetCells());
                // Вокруг лестницы ходят. Перед двойной заходят на ступени, за её площадкой вещей не видно
                RectInt around = flight.IsDouble
                    ? new RectInt(stairs.xMin, stairs.yMin - PassageClearDepth, stairs.width, stairs.height + PassageClearDepth + StairsPlan.CoveredBehind)
                    : new RectInt(stairs.xMin - PassageClearDepth, stairs.yMin - 1, stairs.width + 2 * PassageClearDepth, stairs.height + 1);
                _clear.UnionWith(around.GetCells().Where(c => plan.GetRoom(c) != null));
            }

            _clear.UnionWith(plan.LiftEntrances.SelectMany(l => l.GetCells()));
        }

        // Предпочтение NegativeInfinity запрещает место
        public bool TryPlace(RoomPlan room, FurnitureGroup group, Func<Vector2Int, float> preference = null) {
            List<Vector2Int> positions = new RectInt(room.Bounds.position - Vector2Int.one * 2, room.Bounds.size + Vector2Int.one * 2).GetCells()
                .Where(p => CanPlace(room, group, p))
                .ToList();
            if (positions.Count == 0) {
                return false;
            }

            Dictionary<Vector2Int, float> scores = positions.ToDictionary(p => p,
                p => GetTightness(group, p) + (preference?.Invoke(p) ?? 0f) + (float)_random.NextDouble());
            foreach (Vector2Int position in positions.Where(p => !float.IsNegativeInfinity(scores[p])).OrderByDescending(p => scores[p])) {
                if (!IsRoomWalkable(room, group, position) || !_windows.IsPlaceLeft(room, MoveTo(group, position))) {
                    continue;
                }

                Place(group, position);
                return true;
            }

            return false;
        }

        // Всё или ничего: если что-то не поместилось, уже поставленное убирается
        public bool TryPlaceTogether(params Func<bool>[] placements) {
            HashSet<Vector2Int>[] cells = { _occupied, _hidden, _clear, _carpets };
            Vector2Int[][] saved = cells.Select(c => c.ToArray()).ToArray();
            int furnitureCount = _plan.Furniture.Count;
            if (placements.All(p => p())) {
                return true;
            }

            for (int i = 0; i < cells.Length; i++) {
                cells[i].Clear();
                cells[i].UnionWith(saved[i]);
            }

            _plan.Furniture.RemoveRange(furnitureCount, _plan.Furniture.Count - furnitureCount);
            return false;
        }

        // Вещь оказалась лишней, на её место можно ставить другую
        public void Remove(FurniturePlan item) {
            _plan.Furniture.Remove(item);
            _occupied.ExceptWith(item.Footprint.GetCells());
            _hidden.ExceptWith(GetHiddenCells(item, Vector2Int.zero));
        }

        // Ближе к середине свободного места, а не вплотную к стенам
        public float GetDistanceToWalls(RoomPlan room, RectInt area) {
            return Mathf.Min(area.xMin - room.Bounds.xMin, room.Bounds.xMax - area.xMax, area.yMin - room.Bounds.yMin, room.Bounds.yMax - area.yMax);
        }

        private bool CanPlace(RoomPlan room, FurnitureGroup group, Vector2Int position) {
            foreach (FurniturePlan item in group.Items) {
                bool isFlat = FurnitureShapes.IsFlat(item.Type), isBed = item.Type is FurnitureType.Bed or FurnitureType.BedDouble or FurnitureType.BunkBed or FurnitureType.Mattress;
                RectInt footprint = GetFootprint(item, position);
                foreach (Vector2Int cell in footprint.GetCells()) {
                    if (!room.Cells.Contains(cell) || _plan.BehindStairs.Contains(cell) || _occupied.Contains(cell) || _hidden.Contains(cell) || !isFlat && _clear.Contains(cell) || isBed && _doorways.Contains(cell)) {
                        return false;
                    }
                }

                if (!isFlat && (!IsAtWall(item.Wall, footprint) || !IsVisibleAbove(room, item, position))) {
                    return false;
                }
            }

            return group.ClearCells.All(c => room.Cells.Contains(c + position) && !_occupied.Contains(c + position));
        }

        private bool IsAtWall(Side side, RectInt footprint) {
            RectInt behind = side switch {
                Side.North => new RectInt(footprint.xMin, footprint.yMax, footprint.width, 1),
                Side.South => new RectInt(footprint.xMin, footprint.yMin - 1, footprint.width, 1),
                Side.West => new RectInt(footprint.xMin - 1, footprint.yMin, 1, footprint.height),
                Side.East => new RectInt(footprint.xMax, footprint.yMin, 1, footprint.height),
                _ => default
            };
            return behind.GetCells().All(c => _plan.Walls.Contains(c));
        }

        private bool IsVisibleAbove(RoomPlan room, FurniturePlan item, Vector2Int position) {
            float top = position.y + item.Position.y + FurnitureShapes.Get(item.Type).Height;
            if (!HasSolidWallBeside(item, position, top)) {
                return false;
            }

            foreach (Vector2Int cell in GetHiddenCells(item, position)) {
                // Проём за высоким шкафом не видно, и кажется, что в него не пройти
                bool isPassageHidden = _passages.Contains(cell) && !FitsUnderPassage(item, cell, top);
                if (_occupied.Contains(cell) || _carpets.Contains(cell) || isPassageHidden) {
                    return false;
                }

                bool isBehindWall = !room.Cells.Contains(cell) && !_plan.Walls.Contains(cell) && _plan.IsInside(cell);
                if (isBehindWall && top - GetWallAbove(room, item, position, cell.x) - 1 > (_plan.IsBasement ? MaxHeightOverBasementWall : MaxHeightOverWall)) {
                    return false;
                }
            }

            return true;
        }

        // Ближайшая стена над предметом: у комнаты углом её край не там, где край всей комнаты
        private static int GetWallAbove(RoomPlan room, FurniturePlan item, Vector2Int position, int x) {
            int y = GetFootprint(item, position).yMax;
            while (room.Cells.Contains(new Vector2Int(x, y))) {
                y++;
            }

            return y;
        }

        // Рисунок высокого шкафа боком поднимается над его местом. Будь там проём в боковой стене, казалось бы, что шкаф его загородил
        private bool HasSolidWallBeside(FurniturePlan item, Vector2Int position, float top) {
            if (item.Wall is not (Side.East or Side.West) || FurnitureShapes.Get(item.Type).Height < TallHeight) {
                return true;
            }

            RectInt footprint = GetFootprint(item, position);
            int x = item.Wall == Side.East ? footprint.xMax : footprint.xMin - 1;
            for (int y = footprint.yMax; top - y >= VisibleOverlap; y++) {
                if (!_plan.Walls.Contains(new Vector2Int(x, y))) {
                    return false;
                }
            }

            return true;
        }

        // Проём в задней стене и так закрыт дверью, а низкая вещь перед ним его не прячет
        private static bool FitsUnderPassage(FurniturePlan item, Vector2Int cell, float top) => FurnitureShapes.Get(item.Type).Height < TallHeight || top - cell.y < 1f;

        private static IEnumerable<Vector2Int> GetHiddenCells(FurniturePlan item, Vector2Int position) {
            RectInt footprint = GetFootprint(item, position);
            float top = position.y + item.Position.y + FurnitureShapes.Get(item.Type).Height;
            for (int y = footprint.yMax; top - y >= VisibleOverlap; y++) {
                for (int x = footprint.xMin; x < footprint.xMax; x++) {
                    yield return new Vector2Int(x, y);
                }
            }
        }

        private static RectInt GetFootprint(FurniturePlan item, Vector2Int position) {
            RectInt footprint = item.Footprint;
            footprint.position += position;
            return footprint;
        }

        // Мебель стоит вдоль стен и рядом с другой мебелью, а не посреди пустого места
        private float GetTightness(FurnitureGroup group, Vector2Int position) {
            HashSet<Vector2Int> cells = group.Items.SelectMany(i => GetFootprint(i, position).GetCells()).ToHashSet();
            int border = 0, touching = 0;
            foreach (Vector2Int cell in cells) {
                foreach (Vector2Int neighbour in Neighbours.Select(n => cell + n).Where(n => !cells.Contains(n))) {
                    border++;
                    if (_plan.Walls.Contains(neighbour) || _occupied.Contains(neighbour)) {
                        touching++;
                    }
                }
            }

            return 2f * touching / border;
        }

        // После расстановки из любой свободной клетки комнаты можно дойти до любой другой и до всех дверей
        private bool IsRoomWalkable(RoomPlan room, FurnitureGroup group, Vector2Int position) {
            HashSet<Vector2Int> free = new(room.Cells);
            free.ExceptWith(_occupied);
            free.ExceptWith(group.Items.Where(i => !FurnitureShapes.IsFlat(i.Type)).SelectMany(i => GetFootprint(i, position).GetCells()));
            if (free.Count == 0) {
                return false;
            }

            Queue<Vector2Int> queue = new();
            queue.Enqueue(free.First());
            int count = free.Count, reached = 0;
            free.Remove(queue.Peek());
            while (queue.Count > 0) {
                Vector2Int cell = queue.Dequeue();
                reached++;
                foreach (Vector2Int neighbour in Neighbours.Select(n => cell + n).Where(n => free.Remove(n))) {
                    queue.Enqueue(neighbour);
                }
            }

            return reached == count;
        }

        private void Place(FurnitureGroup group, Vector2Int position) {
            foreach (FurniturePlan item in group.Items) {
                if (!FurnitureShapes.IsFlat(item.Type)) {
                    _occupied.UnionWith(GetFootprint(item, position).GetCells());
                    _hidden.UnionWith(GetHiddenCells(item, position));
                } else {
                    // На край ковра мебель не ставят
                    _clear.UnionWith(GetFootprint(item, position).GetCells());
                    _carpets.UnionWith(GetFootprint(item, position).GetCells());
                }
            }

            _plan.Furniture.AddRange(MoveTo(group, position));
            _clear.UnionWith(group.ClearCells.Select(c => c + position));
        }

        private static List<FurniturePlan> MoveTo(FurnitureGroup group, Vector2Int position) {
            return group.Items.Select(i => new FurniturePlan {
                Type = i.Type, Position = i.Position + position, Wall = i.Wall, IsMirrored = i.IsMirrored
            }).ToList();
        }

        // Туалет бывает глубиной в метр: за порогом сразу унитаз
        private static bool IsNextTo(PassagePlan passage, Vector2Int cell) => Neighbours.Any(n => passage.Area.Contains(cell + n));

        private static int GetClearDepth(PassagePlan passage) => passage.IsToBalcony ? BalconyClearDepth : passage.IsEntrance ? EntranceClearDepth : PassageClearDepth;

        private static IEnumerable<Vector2Int> GetCellsNearPassage(PassagePlan passage, int depth) {
            RectInt area = passage.Area;
            Vector2Int extension = passage.IsInHorizontalWall ? new Vector2Int(0, depth) : new Vector2Int(depth, 0);
            area.min -= extension;
            area.max += extension;
            return area.GetCells();
        }
    }
}
