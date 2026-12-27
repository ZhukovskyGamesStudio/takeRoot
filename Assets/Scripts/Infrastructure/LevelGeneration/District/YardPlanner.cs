using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    // Участок вокруг дома: забор с калиткой, кусты между соседями и вещи. Что стоит во дворе, зависит от того, чем живут хозяева
    public class YardPlanner {
        // Кусты на границе с соседом: где-то почти стеной, где-то редко
        private static readonly Vector2Int DenseBushes = new(2, 3), SparseBushes = new(5, 10);
        private const float DenseChance = 0.5f;
        private const int Attempts = 40;

        // Столько рисунков цветника в конфиге
        private const int FlowerStrips = 4;

        // Крыша нарисована поверх стольких клеток за домом, там ничего не ставим
        private const int HiddenBehindHouse = 8;

        private readonly Random _random;
        private readonly DistrictPlan _plan;

        public YardPlanner(Random random, DistrictPlan plan) {
            _random = random;
            _plan = plan;
        }

        public void PlanAll() {
            List<PlacedHouse> houses = _plan.Houses.Where(h => h.Plan.IsPrivate).ToList();
            ChooseCharacters(houses);
            foreach (PlacedHouse house in _plan.Houses.Where(h => h.Plan.IsApartments)) {
                AddEntrances(house);
            }

            foreach (PlacedHouse house in _plan.Houses.Where(h => h.Plan.IsPublic)) {
                AddFrontGardens(house);
            }

            foreach (PlacedHouse house in houses) {
                AddFences(house);
                AddFrontYard(house);
                AddNearWall(house);
                AddBackYard(house, GetBackYard(house));
            }
        }

        // У каждого подъезда лавочки, под окнами палисадник
        private void AddEntrances(PlacedHouse house) {
            const int distance = 4, benchWidth = 3;
            if (house.Plan.IsEndOn) {
                AddSideEntrances(house);
                return;
            }

            foreach (RectInt door in house.Plan.Passages.Where(p => p.IsEntrance && !p.IsToShop).Select(p => p.Area)) {
                int left = house.Position.x + door.xMin, y = house.Area.yMin - distance;
                TryAdd(FurnitureType.Bench, left - benchWidth - 2, y);
                if (_random.Chance(0.7f)) {
                    TryAdd(FurnitureType.Bench, left + door.width + 2, y);
                }
            }

            AddFrontGardens(house);
        }

        private void AddFrontGardens(PlacedHouse house) {
            const int doorGap = 6;
            int start = house.Area.xMin + 1;
            foreach (int door in house.Plan.Passages.Where(p => p.IsEntrance).Select(p => p.Area.xMin + house.Position.x).OrderBy(x => x).Append(house.Area.xMax - 1 + doorGap)) {
                AddFrontGarden(house, start, door - doorGap);
                start = door + doorGap + 2;
            }
        }

        // Палисадник от подъезда до подъезда: у стены кусты, перед ними сплошной цветник, спереди низкий забор
        private void AddFrontGarden(PlacedHouse house, int from, int to) {
            const int minWidth = 4, fenceDistance = 4;
            const float keptChance = 0.85f;
            int strip = FurnitureShapes.Get(FurnitureType.FlowerStrip).Width, bush = FurnitureShapes.Get(FurnitureType.Bush).Width;
            if (to - from < minWidth || !_random.Chance(keptChance)) {
                return;
            }

            // Хозяйка одного окна сажает цветы, другого — кусты
            int count = (to - from) / strip, left = from + (to - from - count * strip) / 2, last = -1;
            for (int i = 0; i < count; i++) {
                int x = left + i * strip;
                if (_random.Chance(0.72f)) {
                    int view = Enumerable.Range(0, FlowerStrips).Where(v => v != last).OrderBy(_ => _random.Next()).First();
                    FurniturePlan item = new() { Type = FurnitureType.FlowerStrip, Position = new Vector2Int(x, house.Area.yMin - 2), View = last = view, IsMirrored = _random.Chance(0.5f) };
                    if (IsFree(item.Footprint)) {
                        _plan.AddObject(item);
                    }
                } else if (x + bush <= to) {
                    TryAdd(FurnitureType.Bush, x, house.Area.yMin - 3);
                }
            }

            if (!house.Plan.IsPublic && _random.Chance(house.Plan.IsLowRise ? 0.8f : 0.55f)) {
                AddFenceRow(house, from, to, house.Area.yMin - fenceDistance);
            }
        }

        private void AddFenceRow(PlacedHouse house, int from, int to, int y) {
            const int minWidth = 2;
            int start = from;
            for (int x = from; x <= to; x++) {
                if (x < to && IsFree(new RectInt(x, y, 1, 1))) {
                    continue;
                }

                if (x - start >= minWidth) {
                    AddFence(house, new RectInt(start, y, x - start, 1));
                }

                start = x + 1;
            }
        }

        // Лавочка сбоку от тамбура, лицом к дорожке. Кусты вдоль длинных стен и под торцом
        private void AddSideEntrances(PlacedHouse house) {
            const int benchDistance = 4, wallDistance = 3;
            List<RectInt> blocks = house.Plan.GetBlocks();
            foreach (RectInt porch in blocks.Skip(1)) {
                int x = house.Plan.Entrances == Side.West ? porch.xMin - benchDistance : porch.xMax + benchDistance - 3;
                TryAdd(FurnitureType.Bench, x + house.Position.x, porch.yMin + house.Position.y);
            }

            RectInt main = new(blocks[0].position + house.Position, blocks[0].size);
            foreach (int x in new[] { main.xMin - wallDistance - 1, main.xMax + 1 }) {
                // Живая изгородь кусками: где-то разрослась, где-то давно вырублена
                int bush = FurnitureShapes.Get(FurnitureType.Bush).Depth, away = x < main.xMin ? -1 : 1;
                for (int start = main.yMin + _random.Range(2, 12); start < main.yMax - 3; start += _random.Range(9, 22)) {
                    int shift = away * _random.Range(0, 1), end = Mathf.Min(start + bush * _random.Range(3, 5), main.yMax - 3);
                    for (; start < end; start += bush) {
                        int y = start;
                        // За тамбуром куст закрыла бы его крыша
                        if (!blocks.Skip(1).Any(b => y >= b.yMin + house.Position.y && y < b.yMax + house.Position.y + PlacedHouse.RoofHeight && (x < main.xMin) == (b.xMin < blocks[0].xMin))) {
                            TryAddPlant(FurnitureType.Bush, x + shift, y);
                        }
                    }
                }
            }

            AddFrontGarden(house, main.xMin + 1, main.xMax - 1);
        }

        // Лавочка не заслоняет клумбу, а куст не растёт у неё перед сиденьем
        private void TryAddPlant(FurnitureType type, int x, int y) {
            const int gap = 1, distance = 4;
            int width = FurnitureShapes.Get(type).Width;
            bool isNearBench = _plan.Objects.Where(o => o.Type is FurnitureType.Bench or FurnitureType.GarbageBin).Select(o => o.Footprint)
                .Any(b => x < b.xMax + gap && x + width > b.xMin - gap && Mathf.Abs(b.yMin - y) <= distance);
            if (!isNearBench) {
                TryAdd(type, x, y);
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

        // Забор нарисован только спереди, поэтому он идёт по ближнему и дальнему краю участка, а по бокам растут кусты
        private void AddFences(PlacedHouse house) {
            RectInt plot = house.Plot;
            AddFenceRow(house, house.Street == Side.North ? plot.yMin : plot.yMax - 1);

            // У заброшенного дома забор на улицу не сохранился
            if (house.Yard != YardCharacter.Neglected) {
                AddFenceRow(house, GetFenceRow(house));
            }

            AddBorder(plot.xMin, plot);
            // Справа — только если там нет соседа со своей изгородью
            if (_plan.Houses.All(h => h.Plot.xMin != plot.xMax || h.Plot.yMax <= plot.yMin || h.Plot.yMin >= plot.yMax)) {
                AddBorder(plot.xMax - 1, plot);
            }
        }

        // Сосед сзади уже поставил свой забор — второй вплотную не нужен. Калитка и въезд — там, где забор пересекает дорожки
        private void AddFenceRow(PlacedHouse house, int y) {
            int start = house.Plot.xMin + 1, end = house.Plot.xMax - 1;
            for (int x = start; x <= end; x++) {
                // За ларьком и остановкой забор целый, если сам на них не попал
                bool isBroken = x == end || Enumerable.Range(y - 1, 3).Any(row => !_plan.IsFree(new Vector2Int(x, row)) && (row == y || !_plan.Pavilions.Any(p => p.Footprint.Contains(new Vector2Int(x, row)))));
                if (isBroken) {
                    AddFence(house, new RectInt(start, y, x - start, 1));
                    start = x + 1;
                }
            }
        }

        private void AddBorder(int x, RectInt plot) {
            Vector2Int distance = _random.Chance(DenseChance) ? DenseBushes : SparseBushes;
            for (int y = plot.yMin + _random.Range(1, 3); y < plot.yMax - 3; y += _random.Range(distance.x, distance.y)) {
                TryAdd(FurnitureType.Bush, x - 1 + _random.Range(-1, 1), y);
            }
        }

        private void AddFence(PlacedHouse house, RectInt area) {
            if (area.width > 0) {
                _plan.AddFence(new FencePlan { Area = area, Owner = house });
            }
        }

        // Забор со стороны улицы, а у дома на поперечной улице — перед входом
        private static int GetFenceRow(PlacedHouse house) => house.IsStreetOnNorth ? house.Plot.yMax - 1 : house.Plot.yMin;

        private void AddFrontYard(PlacedHouse house) {
            RectInt area = house.Area;
            bool isNorth = house.IsStreetOnNorth;
            PassagePlan entrance = house.Plan.Passages.First(p => p.IsEntrance && !house.Plan.IsWorkshopEntrance(p));
            int gateStart = house.Position.x + entrance.Area.xMin - 1, gateEnd = gateStart + 4;
            int nearFence = GetFenceRow(house) + (isNorth ? -1 : 1);

            // Ящик у калитки, с той стороны, что ближе к руке
            int[] besideGate = _random.Chance(0.5f) ? new[] { gateStart - 1, gateEnd } : new[] { gateEnd, gateStart - 1 };
            if (!TryAdd(FurnitureType.Mailbox, besideGate[0], nearFence)) {
                TryAdd(FurnitureType.Mailbox, besideGate[1], nearFence);
            }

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
            const int porchReach = 2;
            FurnitureShape bush = FurnitureShapes.Get(FurnitureType.Bush);
            for (int i = 0; i < groups; i++) {
                int count = _random.Range(1, 2), x = _random.Range(0, house.Plan.Size.x - bush.Width * count);
                for (int j = 0; j < count; j++) {
                    int column = x + j * bush.Width;
                    // Крыльцо шире двери на клетку с каждой стороны, и ещё клетка свободна
                    if (house.Plan.Passages.Any(p => p.IsEntrance && column < p.Area.xMax + porchReach && column + bush.Width > p.Area.xMin - porchReach)) {
                        continue;
                    }

                    TryAdd(FurnitureType.Bush, house.Position.x + column, GetFacade(house, column) - bush.Depth - _random.Range(0, 1));
                }
            }
        }

        private static RectInt GetBackYard(PlacedHouse house) {
            RectInt plot = house.Plot;
            int bottom = house.IsStreetOnNorth ? plot.yMin + 1 : house.Area.yMax + HiddenBehindHouse + house.Lift;
            int top = house.IsStreetOnNorth ? house.Area.yMin - 2 : plot.yMax - 1;
            return new RectInt(plot.xMin + 2, bottom, plot.width - 4, Mathf.Max(0, top - bottom));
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
            if (yard.height <= shape.Depth) {
                return;
            }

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

        private bool IsFree(RectInt area) => _plan.IsFree(area);

        private bool TryAdd(FurnitureType type, int x, int y) {
            FurniturePlan item = new() { Type = type, Position = new Vector2Int(x, y) };
            if (!IsFree(item.Footprint) || _plan.IsTouchingPavilion(item.Drawn)) {
                return false;
            }

            _plan.AddObject(item);
            return true;
        }
    }
}
