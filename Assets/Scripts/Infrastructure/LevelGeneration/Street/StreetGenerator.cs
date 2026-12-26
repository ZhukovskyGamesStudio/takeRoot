using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    public class StreetGenerator {
        private static readonly RectInt Area = new(-34, -8, 194, 108);

        // Две полосы, по обе стороны тротуар. Крайние ряды дороги прячутся под бордюром
        private static readonly RectInt Road = new(-34, 37, 194, 13);
        private const int SidewalkDepth = 4;

        // Между тротуаром и фасадом — палисадник. Южные дома стоят глубже: их задняя стена высотой в шесть клеток видна поверх двора
        private const int NorthYard = 5;
        private const int SouthYard = 8;
        private const int StreetStart = -24, StreetEnd = 149;
        private const int MinHouseGap = 7, MaxHouseGap = 11;
        private const int CrossingWidth = 5;
        private const int PolesDistance = 26;
        private const int WallHeight = 6;

        private readonly Random _random;
        private readonly HouseGenerator _houses;
        private StreetPlan _plan;

        public StreetGenerator(int seed) {
            _random = new Random(seed);
            _houses = new HouseGenerator(_random);
        }

        public StreetPlan Generate() {
            _plan = new StreetPlan { Area = Area, Road = Road };
            _plan.Sidewalks.Add(new RectInt(Road.xMin, Road.yMax - 1, Road.width, SidewalkDepth));
            _plan.Sidewalks.Add(new RectInt(Road.xMin, Road.yMin + 1 - SidewalkDepth, Road.width, SidewalkDepth));
            BuildSide(false);
            BuildSide(true);
            AddCrossing();
            foreach (PlacedHouse house in _plan.Houses) {
                AddYard(house);
            }

            AddPoles();
            AddLampposts();
            AddTrees();
            ChooseStyles();
            Vector2Int center = Vector2Int.RoundToInt(Road.center);
            _plan.StartHouse = _plan.Houses.Where(h => !h.IsStreetOnNorth).OrderBy(h => Mathf.Abs(h.Area.center.x - center.x)).First();
            return _plan;
        }

        private void ChooseStyles() {
            int first = _random.Next(1000);
            for (int i = 0; i < _plan.Houses.Count; i++) {
                _plan.Houses[i].StyleNumber = first + i;
            }
        }

        private void BuildSide(bool isStreetOnNorth) {
            // Соседние дома не повторяют схему друг друга
            List<HouseScheme> schemes = new() { HouseScheme.OneBedroom, HouseScheme.TwoBedrooms, HouseScheme.CentralCorridor };
            HouseScheme? previous = null;
            int x = StreetStart + _random.Range(0, 5);
            while (true) {
                HouseScheme scheme = _random.Pick(schemes.Where(s => s != previous).ToList());
                HousePlan house = _houses.Generate(scheme, isStreetOnNorth);
                if (x + house.Size.x > StreetEnd) {
                    return;
                }

                int y = isStreetOnNorth ? Road.yMin + 1 - SidewalkDepth - SouthYard - house.Size.y : Road.yMax - 1 + SidewalkDepth + NorthYard;
                PlacedHouse placed = new() { Plan = house, Position = new Vector2Int(x, y), IsStreetOnNorth = isStreetOnNorth };
                _plan.Houses.Add(placed);
                foreach (PassagePlan entrance in house.Passages.Where(p => p.IsEntrance)) {
                    AddPath(placed, entrance);
                }

                previous = scheme;
                x += house.Size.x + _random.Range(MinHouseGap, MaxHouseGap);
            }
        }

        // Дорожка от тротуара до порога
        private void AddPath(PlacedHouse house, PassagePlan entrance) {
            int x = house.Position.x + entrance.Area.xMin - 1;
            _plan.Sidewalks.Add(house.IsStreetOnNorth
                ? new RectInt(x, house.Area.yMax - 1, 4, SouthYard + 1)
                : new RectInt(x, house.Area.yMin - NorthYard, 4, NorthYard + 1));
        }

        private void AddCrossing() {
            int x = Mathf.RoundToInt(Road.center.x) + _random.Range(-20, 20);
            _plan.Crossings.Add(new RectInt(x, Road.yMin + 1, CrossingWidth, Road.height - 2));
            Add(FurnitureType.RoadSign, x - 1, Road.yMax);
            Add(FurnitureType.RoadSign, x + CrossingWidth, Road.yMin - 1);
        }

        private void AddYard(PlacedHouse house) {
            RectInt area = house.Area;
            int yardY = house.IsStreetOnNorth ? area.yMax : area.yMin - NorthYard;
            int gardenDepth = house.IsStreetOnNorth ? SouthYard : NorthYard;

            // Живая изгородь вдоль тротуара или кусты под стеной, но никогда не поперёк дорожки
            bool isHedge = _random.Chance(0.5f);
            int bushY = house.IsStreetOnNorth ? yardY + gardenDepth - 2 : isHedge ? yardY : area.yMin - 2;
            for (int x = area.xMin; x + 3 <= area.xMax; x += 3) {
                if (isHedge || _random.Chance(0.4f)) {
                    TryAdd(FurnitureType.Bush, x, bushY);
                }
            }

            // Бак у тротуара рядом с дорожкой: оттуда его забирает мусоровоз
            PassagePlan entrance = house.Plan.Passages.First(p => p.IsEntrance);
            int binX = house.Position.x + entrance.Area.xMax + 2;
            int binY = house.IsStreetOnNorth ? yardY + gardenDepth - 1 : yardY + 1;
            FurnitureType bin = _random.Chance(0.75f) ? FurnitureType.GarbageBin : FurnitureType.GarbageContainer;
            _plan.Objects.RemoveAll(o => o.Type == FurnitureType.Bush && o.Footprint.Overlaps(new RectInt(binX, binY - 1, 4, 4)));
            TryAdd(bin, binX, binY);

            int crates = _random.Range(0, 2);
            for (int i = 0; i < crates; i++) {
                TryAdd(FurnitureType.HumanCrate, area.xMax + 1, area.yMin + 2 + i * 3);
            }
        }

        private void AddPoles() {
            for (int x = Road.xMin + 6; x < Road.xMax; x += PolesDistance) {
                TryAdd(FurnitureType.PowerPole, x, Road.yMin - 1, true);
            }
        }

        // По обеим сторонам дороги в шахматном порядке, на южной стороне между столбами
        private void AddLampposts() {
            for (int x = Road.xMin + 6; x < Road.xMax; x += PolesDistance) {
                TryAdd(FurnitureType.Lamppost, x, Road.yMax, true);
                TryAdd(FurnitureType.Lamppost, x + PolesDistance / 2, Road.yMin - 1, true);
            }
        }

        // Во дворах и за домами: крона большая и не должна закрывать ни дом, ни дорогу
        private void AddTrees() {
            const int attempts = 400, distance = 11;
            List<Vector2Int> trees = new();
            for (int i = 0; i < attempts; i++) {
                Vector2Int cell = new(_random.Range(Area.xMin + 5, Area.xMax - 7), _random.Range(Area.yMin + 2, Area.yMax - 8));
                RectInt crown = new(cell.x - 4, cell.y, 10, 14);
                bool isCovering = crown.Overlaps(Road) || _plan.Houses.Any(h => crown.Overlaps(WithWalls(h.Area))) ||
                                  _plan.Sidewalks.Any(s => s.Contains(cell) || s.Contains(cell + Vector2Int.one));
                if (isCovering || trees.Any(t => (t - cell).sqrMagnitude < distance * distance)) {
                    continue;
                }

                if (TryAdd(FurnitureType.RegularTree, cell.x, cell.y)) {
                    trees.Add(cell);
                }
            }
        }

        private static RectInt WithWalls(RectInt house) => new(house.xMin, house.yMin, house.width, house.height + WallHeight);

        private bool TryAdd(FurnitureType type, int x, int y, bool isOnSidewalk = false) {
            FurniturePlan item = new() { Type = type, Position = new Vector2Int(x, y) };
            bool isBlocked = item.Footprint.GetCells().Any(c => isOnSidewalk ? _plan.Crossings.Any(r => r.Contains(new Vector2Int(c.x, r.y))) : _plan.IsBuilt(c)) ||
                             _plan.Objects.Any(o => o.Footprint.Overlaps(item.Footprint));
            if (isBlocked) {
                return false;
            }

            _plan.Objects.Add(item);
            return true;
        }

        private void Add(FurnitureType type, int x, int y) {
            _plan.Objects.Add(new FurniturePlan { Type = type, Position = new Vector2Int(x, y) });
        }
    }
}
