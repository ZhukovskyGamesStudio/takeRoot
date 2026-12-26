using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    // Участок вокруг дома: забор с калиткой, кусты между соседями и вещи. Что стоит во дворе, зависит от того, чем живут хозяева
    public class YardPlanner {
        // Дом на улице может быть крайним, тогда участок заканчивается в стольких клетках от него
        private const int EdgeYard = 5;

        // Кусты на границе с соседом: где-то почти стеной, где-то редко
        private static readonly Vector2Int DenseBushes = new(3, 4), SparseBushes = new(5, 10);
        private const float DenseChance = 0.5f;
        private const int Attempts = 40;

        // Крыша нарисована поверх стольких клеток за домом, там ничего не ставим
        private const int HiddenBehindHouse = 8;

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
            ChooseCharacters(houses);
            int left = houses[0].Area.xMin - EdgeYard;
            for (int i = 0; i < houses.Count; i++) {
                PlacedHouse house = houses[i];
                int right = i + 1 < houses.Count ? (house.Area.xMax + houses[i + 1].Area.xMin) / 2 : house.Area.xMax + EdgeYard - 1;
                AddFences(house, left, right, i == houses.Count - 1);
                AddFrontYard(house);
                AddNearWall(house);
                AddBackYard(house, GetBackYard(house, left + 2, right - 2));
                left = right;
            }
        }

        // Соседи не похожи друг на друга
        private void ChooseCharacters(List<PlacedHouse> houses) {
            List<YardCharacter> left = new();
            YardCharacter? previous = null;
            foreach (PlacedHouse house in houses) {
                if (left.All(c => c == previous)) {
                    left.AddRange((YardCharacter[])Enum.GetValues(typeof(YardCharacter)));
                }

                house.Yard = _random.Pick(left.Where(c => c != previous).ToList());
                left.Remove(house.Yard);
                previous = house.Yard;
            }
        }

        private void AddFences(PlacedHouse house, int left, int right, bool isLast) {
            int front = GetFenceRow(house);
            int back = house.IsStreetOnNorth ? _southEdge : _northEdge;
            int bottom = Mathf.Min(front, back), height = Mathf.Abs(front - back) + 1;
            AddBorder(left, bottom, height);
            if (isLast) {
                AddBorder(right, bottom, height);
            }

            int start = left + 1, end = right - 1;
            AddFence(house, new RectInt(start, back, end - start + 1, 1));

            // У заброшенного дома забор на улицу не сохранился
            if (house.Yard == YardCharacter.Neglected) {
                return;
            }

            // Калитка и въезд — там, где забор пересекает дорожки
            for (int x = start; x <= end + 1; x++) {
                bool isGate = _plan.Sidewalks.Any(s => s.Contains(new Vector2Int(x, front)));
                if (isGate || x == end + 1) {
                    AddFence(house, new RectInt(start, front, x - start, 1));
                    start = x + 1;
                }
            }
        }

        private void AddBorder(int x, int bottom, int height) {
            Vector2Int distance = _random.Chance(DenseChance) ? DenseBushes : SparseBushes;
            for (int y = bottom + _random.Range(1, 3); y < bottom + height - 2; y += _random.Range(distance.x, distance.y)) {
                TryAdd(FurnitureType.Bush, x - 1 + _random.Range(-1, 1), y);
            }
        }

        private void AddFence(PlacedHouse house, RectInt area) {
            if (area.width > 0) {
                _plan.Fences.Add(new FencePlan { Area = area, Owner = house });
            }
        }

        private int GetFenceRow(PlacedHouse house) {
            return house.IsStreetOnNorth ? house.Area.yMax + house.Setback + _frontYardSouth - 1 : house.Area.yMin - house.Setback - _frontYardNorth;
        }

        private void AddFrontYard(PlacedHouse house) {
            RectInt area = house.Area;
            bool isNorth = house.IsStreetOnNorth;
            PassagePlan entrance = house.Plan.Passages.First(p => p.IsEntrance && !house.Plan.IsWorkshopEntrance(p));
            int gateStart = house.Position.x + entrance.Area.xMin - 1, gateEnd = gateStart + 4;
            int nearFence = GetFenceRow(house) + (isNorth ? -1 : 1);

            // Ящик у калитки, с той стороны, что ближе к руке
            TryAdd(FurnitureType.Mailbox, _random.Chance(0.5f) ? gateStart - 1 : gateEnd, nearFence);
            if (_random.Chance(0.4f)) {
                int inside = nearFence + (isNorth ? -2 : 1);
                TryAdd(FurnitureType.GarbageBin, _random.Chance(0.5f) ? gateEnd + 1 : gateStart - 4, inside);
            }

            // У домов напротив эту сторону закрывает сам дом
            if (isNorth) {
                return;
            }

            AddFlowerBeds(house);

            // Ящик у входа в мастерскую
            PassagePlan workshop = house.Plan.Passages.FirstOrDefault(p => p.IsEntrance && house.Plan.IsWorkshopEntrance(p));
            if (workshop != null && _random.Chance(0.7f)) {
                TryAdd(FurnitureType.HumanCrate, house.Position.x + workshop.Area.xMax + 1, area.yMin - 1);
            }
        }

        private void AddFlowerBeds(PlacedHouse house) {
            float chance = house.Yard switch { YardCharacter.Flowers => 0.9f, YardCharacter.Family => 0.4f, _ => 0f };
            foreach (WindowPlan window in house.Plan.Windows.Where(w => w.IsSeenFromOutside && w.Position.y + house.Position.y == GetFacade(house, w.Position.x))) {
                if (_random.Chance(chance)) {
                    TryAdd(FurnitureType.FlowerBed, house.Position.x + window.Position.x + _random.Range(-1, 1), house.Position.y + window.Position.y - 1);
                }
            }
        }

        // Стена, которая обращена к нам: у северных домов это фасад, у южных — задняя
        private void AddNearWall(PlacedHouse house) {
            switch (house.Yard) {
                case YardCharacter.Flowers:
                    AddBench(house);
                    AddBushes(house, _random.Range(2, 3));
                    break;
                case YardCharacter.Gardener:
                    TryAddNearWall(house, FurnitureType.Woodpile);
                    TryAddNearWall(house, GetBarrelGroup());
                    AddBushes(house, 1);
                    break;
                case YardCharacter.Family:
                    AddBench(house);
                    AddBushes(house, 1);
                    break;
                case YardCharacter.Neglected:
                    AddBushes(house, 1);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(house.Yard), house.Yard, null);
            }
        }

        // Скамейка стоит под окном
        private void AddBench(PlacedHouse house) {
            FurnitureShape shape = FurnitureShapes.Get(FurnitureType.Bench);
            List<WindowPlan> windows = house.Plan.Windows.Where(w => w.Position.y + house.Position.y == GetFacade(house, w.Position.x)).ToList();
            for (int i = 0; i < Attempts && windows.Count > 0; i++) {
                WindowPlan window = _random.Pick(windows);
                int x = house.Position.x + window.Position.x + (WindowPlan.Width - shape.Width) / 2;
                if (TryAdd(FurnitureType.Bench, x, house.Position.y + window.Position.y - 1)) {
                    return;
                }
            }
        }

        // Кусты у стены кучками, чуть вразнобой
        private void AddBushes(PlacedHouse house, int groups) {
            FurnitureShape bush = FurnitureShapes.Get(FurnitureType.Bush);
            for (int i = 0; i < groups; i++) {
                int count = _random.Range(1, 2), x = _random.Range(0, house.Plan.Size.x - bush.Width * count);
                for (int j = 0; j < count; j++) {
                    int column = x + j * bush.Width;
                    TryAdd(FurnitureType.Bush, house.Position.x + column, GetFacade(house, column) - bush.Depth - _random.Range(0, 1));
                }
            }
        }

        private RectInt GetBackYard(PlacedHouse house, int xMin, int xMax) {
            int bottom = house.IsStreetOnNorth ? _southEdge + 1 : house.Area.yMax + HiddenBehindHouse + house.Lift;
            int top = house.IsStreetOnNorth ? house.Area.yMin - 2 : _northEdge;
            return new RectInt(xMin, bottom, xMax - xMin + 1, top - bottom);
        }

        private void AddBackYard(PlacedHouse house, RectInt yard) {
            switch (house.Yard) {
                case YardCharacter.Flowers:
                    if (_random.Chance(0.5f)) {
                        AddClothesline(yard);
                    }

                    break;
                case YardCharacter.Gardener:
                    AddGarden(house, yard);
                    break;
                case YardCharacter.Family:
                    AddDogHouse(yard);
                    AddClothesline(yard);
                    break;
                case YardCharacter.Neglected:
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(house.Yard), house.Yard, null);
            }
        }

        // Огород в углу участка у заднего забора, между грядками можно пройти
        private void AddGarden(PlacedHouse house, RectInt yard) {
            FurnitureShape bed = FurnitureShapes.Get(FurnitureType.VegetableBed);
            int columns = _random.Range(2, 3), stepX = bed.Width + 1, stepY = bed.Depth + 2;
            int rows = Mathf.Min(2, yard.height / stepY);
            bool isLeft = _random.Chance(0.5f);
            for (int row = 0; row < rows; row++) {
                for (int column = 0; column < columns; column++) {
                    int x = isLeft ? yard.xMin + 1 + column * stepX : yard.xMax - 1 - bed.Width - column * stepX;
                    int y = house.IsStreetOnNorth ? yard.yMin + 1 + row * stepY : yard.yMax - 1 - bed.Depth - row * stepY;
                    TryAdd(FurnitureType.VegetableBed, x, y);
                }
            }
        }

        // Конура у изгороди
        private void AddDogHouse(RectInt yard) {
            FurnitureShape shape = FurnitureShapes.Get(FurnitureType.DogHouse);
            int x = _random.Chance(0.5f) ? yard.xMin + 1 : yard.xMax - shape.Width - 1;
            TryAdd(FurnitureType.DogHouse, x, _random.Range(yard.yMin, yard.yMax - shape.Depth));
        }

        private void AddClothesline(RectInt yard) {
            FurnitureShape shape = FurnitureShapes.Get(FurnitureType.Clothesline);
            if (yard.width < shape.Width || yard.height < 1) {
                return;
            }

            // Бельё нарисовано выше клетки, на которой стоит: позади него ничего не должно быть
            int hidden = Mathf.CeilToInt(shape.Height);
            for (int i = 0; i < Attempts; i++) {
                Vector2Int position = new(_random.Range(yard.xMin, yard.xMax - shape.Width), _random.Range(yard.yMin, yard.yMax - 1));
                if (IsFree(new RectInt(position.x - 1, position.y, shape.Width + 2, hidden)) && TryAdd(FurnitureType.Clothesline, position.x, position.y)) {
                    return;
                }
            }
        }

        private FurnitureType[] GetBarrelGroup() {
            return _random.Range(0, 2) switch {
                0 => new[] { FurnitureType.Barrel },
                1 => new[] { FurnitureType.Barrel, FurnitureType.HumanCrate },
                _ => new[] { FurnitureType.HumanCrate, FurnitureType.Barrel }
            };
        }

        // Ставит вещи вплотную друг к другу, но в клетке от крыльца и других вещей. Окна они не закрывают
        private void TryAddNearWall(PlacedHouse house, params FurnitureType[] group) {
            int width = group.Sum(t => FurnitureShapes.Get(t).Width);
            for (int i = 0; i < Attempts; i++) {
                int x = _random.Range(0, house.Plan.Size.x - width);
                int wall = GetFacade(house, x);
                bool isStraight = GetFacade(house, x + width - 1) == wall;
                bool isUnderWindow = house.Plan.Windows.Any(w => w.Position.x < x + width && x < w.Position.x + WindowPlan.Width && w.Position.y + house.Position.y == wall);
                if (!isStraight || isUnderWindow || !IsFree(new RectInt(house.Position.x + x - 1, wall - 1, width + 2, 1))) {
                    continue;
                }

                int start = house.Position.x + x;
                foreach (FurnitureType type in group) {
                    TryAdd(type, start, wall - 1);
                    start += FurnitureShapes.Get(type).Width;
                }

                return;
            }
        }

        // Ряд, в котором стоит обращённая к нам стена над этим столбцом: пристройка может быть короче дома
        private static int GetFacade(PlacedHouse house, int x) {
            RectInt block = house.Plan.GetBlocks().First(b => b.xMin <= x && x < b.xMax);
            return house.Position.y + block.yMin;
        }

        private bool IsFree(RectInt area) {
            return !_plan.Objects.Any(o => o.Footprint.Overlaps(area)) && !area.GetCells().Any(_plan.IsBuilt);
        }

        private bool TryAdd(FurnitureType type, int x, int y) {
            FurniturePlan item = new() { Type = type, Position = new Vector2Int(x, y) };
            if (!IsFree(item.Footprint)) {
                return false;
            }

            _plan.Objects.Add(item);
            return true;
        }
    }
}
