using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    // Участок вокруг дома: забор с калиткой, палисадник со стороны улицы и хозяйство позади дома
    public class YardPlanner {
        // Дом на улице может быть крайним, тогда участок заканчивается в стольких клетках от него
        private const int EdgeYard = 5;
        private const int Attempts = 40;

        // Крыша нарисована поверх стольких клеток за домом, там ничего не ставим
        private const int HiddenBehindHouse = 7;

        private readonly Random _random;
        private readonly StreetPlan _plan;
        private readonly int _frontYardNorth, _frontYardSouth, _northEdge, _southEdge;

        public YardPlanner(Random random, StreetPlan plan, int frontYardNorth, int frontYardSouth, int southEdge, int northEdge) {
            _random = random;
            _plan = plan;
            _frontYardNorth = frontYardNorth;
            _frontYardSouth = frontYardSouth;
            _southEdge = southEdge;
            _northEdge = northEdge;
        }

        public void PlanSide(List<PlacedHouse> houses) {
            int left = houses[0].Area.xMin - EdgeYard;
            for (int i = 0; i < houses.Count; i++) {
                PlacedHouse house = houses[i];
                int right = i + 1 < houses.Count ? (house.Area.xMax + houses[i + 1].Area.xMin) / 2 : house.Area.xMax + EdgeYard - 1;
                AddFences(house, left, right, i == houses.Count - 1);
                AddFrontYard(house);
                AddBackYard(house, left + 1, right - 1);
                left = right;
            }
        }

        private void AddFences(PlacedHouse house, int left, int right, bool isLast) {
            int front = house.IsStreetOnNorth ? house.Area.yMax + _frontYardSouth - 1 : house.Area.yMin - _frontYardNorth;
            int back = house.IsStreetOnNorth ? _southEdge : _northEdge;
            int bottom = Mathf.Min(front, back), height = Mathf.Abs(front - back) + 1;
            AddFence(house, new RectInt(left, bottom, 1, height));
            if (isLast) {
                AddFence(house, new RectInt(right, bottom, 1, height));
            }

            AddFence(house, new RectInt(left + 1, back, right - left - 1, 1));

            // Калитка и въезд — там, где забор пересекает дорожки
            int start = left + 1;
            for (int x = left + 1; x <= right; x++) {
                bool isGate = _plan.Sidewalks.Concat(_plan.Driveways).Any(s => s.Contains(new Vector2Int(x, front)));
                if (isGate || x == right) {
                    AddFence(house, new RectInt(start, front, x - start, 1));
                    start = x + 1;
                }
            }
        }

        private void AddFence(PlacedHouse house, RectInt area) {
            if (area.width > 0) {
                _plan.Fences.Add(new FencePlan { Area = area, Owner = house });
            }
        }

        private void AddFrontYard(PlacedHouse house) {
            RectInt area = house.Area;
            bool isNorth = house.IsStreetOnNorth;
            int fenceY = isNorth ? area.yMax + _frontYardSouth - 1 : area.yMin - _frontYardNorth;
            PassagePlan entrance = house.Plan.Passages.First(p => p.IsEntrance && !house.Plan.IsWorkshopEntrance(p));
            int gateX = house.Position.x + entrance.Area.xMin - 1, gateEnd = gateX + 4;

            // Ящик у калитки, бак с другой стороны: оттуда его забирает мусоровоз
            int nearFence = isNorth ? fenceY - 1 : fenceY + 1;
            TryAdd(FurnitureType.Mailbox, gateX - 1, nearFence);
            TryAdd(_random.Chance(0.75f) ? FurnitureType.GarbageBin : FurnitureType.GarbageContainer, gateEnd, isNorth ? nearFence - 1 : nearFence);

            // Живая изгородь вдоль забора
            if (_random.Chance(0.6f)) {
                for (int x = area.xMin; x + 3 <= area.xMax; x += 3) {
                    if (_random.Chance(0.85f)) {
                        TryAdd(FurnitureType.Bush, x, isNorth ? fenceY - 2 : fenceY + 1);
                    }
                }
            }

            // Под окнами клумбы и скамейка. У домов напротив эту сторону закрывает сам дом
            if (isNorth) {
                return;
            }

            foreach (WindowPlan window in house.Plan.Windows.Where(w => w.IsSeenFromOutside && w.Position.y + area.yMin == GetFacade(house, w.Position.x))) {
                TryAdd(_random.Chance(0.7f) ? FurnitureType.FlowerBed : FurnitureType.Bench, area.xMin + window.Position.x, area.yMin + window.Position.y - 1);
            }

            TryAdd(FurnitureType.Barrel, _random.Chance(0.5f) ? area.xMin : area.xMax - 2, area.yMin - 1);
        }

        private void AddBackYard(PlacedHouse house, int xMin, int xMax) {
            RectInt area = house.Area;
            RectInt yard = house.IsStreetOnNorth
                ? new RectInt(xMin + 1, _southEdge + 2, xMax - xMin - 1, area.yMin - _southEdge - 3)
                : new RectInt(xMin + 1, area.yMax + HiddenBehindHouse, xMax - xMin - 1, _northEdge - area.yMax - HiddenBehindHouse);
            if (house.IsStreetOnNorth) {
                // У задней стены, на виду. Поленница и бочка не должны закрывать окна
                foreach (FurnitureType type in new[] { FurnitureType.Woodpile, FurnitureType.Barrel, FurnitureType.HumanCrate }) {
                    if (_random.Chance(0.7f)) {
                        TryAddNearWall(type, house);
                    }
                }

                if (_random.Chance(0.6f)) {
                    TryAddNearWall(FurnitureType.Bench, house);
                }
            }

            AddGarden(yard);
            List<FurnitureType> items = new() { FurnitureType.Clothesline, FurnitureType.Sandbox, FurnitureType.DogHouse };
            foreach (FurnitureType type in items.Where(_ => _random.Chance(0.65f)).ToList()) {
                TryAddSomewhere(type, yard);
            }
        }

        // Огород: одинаковые грядки ровными рядами, между ними можно пройти
        private void AddGarden(RectInt yard) {
            FurnitureShape bed = FurnitureShapes.Get(FurnitureType.VegetableBed);
            int columns = _random.Range(1, 3), rows = _random.Range(1, 2);
            Vector2Int size = new(columns * (bed.Width + 1) - 1, rows * (bed.Depth + 1) - 1);
            if (yard.width < size.x || yard.height < size.y) {
                return;
            }

            for (int i = 0; i < Attempts; i++) {
                RectInt garden = new(_random.Range(yard.xMin, yard.xMax - size.x), _random.Range(yard.yMin, yard.yMax - size.y), size.x, size.y);
                if (!IsFree(garden, 1)) {
                    continue;
                }

                for (int column = 0; column < columns; column++) {
                    for (int row = 0; row < rows; row++) {
                        TryAdd(FurnitureType.VegetableBed, garden.xMin + column * (bed.Width + 1), garden.yMin + row * (bed.Depth + 1));
                    }
                }

                return;
            }
        }

        private void TryAddSomewhere(FurnitureType type, RectInt yard) {
            FurnitureShape shape = FurnitureShapes.Get(type);
            if (yard.width < shape.Width || yard.height < shape.Depth) {
                return;
            }

            for (int i = 0; i < Attempts; i++) {
                Vector2Int position = new(_random.Range(yard.xMin, yard.xMax - shape.Width), _random.Range(yard.yMin, yard.yMax - shape.Depth));
                if (IsFree(new RectInt(position.x, position.y, shape.Width, shape.Depth), 1)) {
                    TryAdd(type, position.x, position.y);
                    return;
                }
            }
        }

        private void TryAddNearWall(FurnitureType type, PlacedHouse house) {
            int width = FurnitureShapes.Get(type).Width;
            for (int i = 0; i < Attempts; i++) {
                int x = _random.Range(0, house.Plan.Size.x - width);
                int wall = GetFacade(house, x);
                bool isStraight = GetFacade(house, x + width - 1) == wall;
                bool isUnderWindow = type != FurnitureType.Bench &&
                                     house.Plan.Windows.Any(w => w.Position.x < x + width && x < w.Position.x + WindowPlan.Width && w.Position.y + house.Area.yMin == wall);
                if (isStraight && !isUnderWindow && IsFree(new RectInt(house.Position.x + x, wall - 1, width, 1), 0) &&
                    TryAdd(type, house.Position.x + x, wall - 1)) {
                    return;
                }
            }
        }

        // Ряд, в котором стоит обращённая к нам стена над этим столбцом: пристройка может быть короче дома
        private static int GetFacade(PlacedHouse house, int x) {
            RectInt block = house.Plan.GetBlocks().First(b => b.xMin <= x && x < b.xMax);
            return house.Position.y + block.yMin;
        }

        private bool IsFree(RectInt area, int margin) {
            RectInt wide = new(area.xMin - margin, area.yMin - margin, area.width + margin * 2, area.height + margin * 2);
            return !_plan.Objects.Any(o => o.Footprint.Overlaps(wide)) && !wide.GetCells().Any(_plan.IsBuilt);
        }

        private bool TryAdd(FurnitureType type, int x, int y) {
            FurniturePlan item = new() { Type = type, Position = new Vector2Int(x, y) };
            if (!IsFree(item.Footprint, 0)) {
                return false;
            }

            _plan.Objects.Add(item);
            return true;
        }
    }
}
