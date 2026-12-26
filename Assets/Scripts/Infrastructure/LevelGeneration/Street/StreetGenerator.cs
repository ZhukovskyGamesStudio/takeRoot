using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    public class StreetGenerator {
        private static readonly RectInt Area = new(-34, -10, 194, 114);

        // Две полосы, по обе стороны тротуар. Крайние ряды дороги прячутся под бордюром
        private static readonly RectInt Road = new(-34, 41, 194, 13);
        private const int SidewalkDepth = 4;

        // Между тротуаром и фасадом — палисадник. Южные дома стоят глубже: их задняя стена высотой в шесть клеток видна поверх двора
        private const int NorthYard = 7;
        private const int SouthYard = 12;
        private const int StreetStart = -24, StreetEnd = 149;
        // Между домами то просто изгородь, то место для большого дерева
        private static readonly Vector2Int NarrowGap = new(8, 11), WideGap = new(13, 15);
        private const int CrossingWidth = 5;
        private const int LastChanceDistance = 20;

        // Пока не прошли все стили, ни один не повторяется
        private const int StylesInTurn = 6;
        private const int LampsDistance = 26;
        private const int PathWidth = 4;
        // Столбы, фонари и баки на тротуаре не сливаются друг с другом
        private const int SidewalkGap = 3;

        // Дома стоят не по линейке: каждый отступает от улицы по-своему
        private const int MaxSetback = 3;

        // Задние заборы. Южный — в пределах видимости камеры
        private const int SouthFence = -8, NorthFence = 100;

        // Стены и крыша нарисованы поверх стольких клеток за домом
        private const int RoofHeight = 8;
        private const int CrownOverRoof = 3;
        private const int TrunkHeight = 8;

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
            NumberHouses();
            YardPlanner yards = new(_random, _plan, NorthYard, SouthYard, SouthFence, NorthFence);
            foreach (IGrouping<bool, PlacedHouse> side in _plan.Houses.GroupBy(h => h.IsStreetOnNorth)) {
                yards.PlanSide(side.OrderBy(h => h.Position.x).ToList());
            }

            AddPoles();
            AddLampposts();
            AddLitter();
            AddTrees();
            ChooseStyles();
            Vector2Int center = Vector2Int.RoundToInt(Road.center);
            _plan.StartHouse = _plan.Houses.Where(h => h.Plan.Upper != null).OrderBy(h => Mathf.Abs(h.Area.center.x - center.x)).First();
            return _plan;
        }

        private void NumberHouses() {
            foreach (IGrouping<bool, PlacedHouse> side in _plan.Houses.GroupBy(h => h.IsStreetOnNorth)) {
                int number = side.Key ? 2 : 1;
                foreach (PlacedHouse house in side.OrderBy(h => h.Position.x)) {
                    house.Number = number;
                    number += 2;
                }
            }
        }

        private void ChooseStyles() {
            List<int> left = new();
            int previous = -1;
            foreach (PlacedHouse house in _plan.Houses) {
                if (left.All(s => s == previous)) {
                    left.AddRange(Enumerable.Range(0, StylesInTurn));
                }

                house.StyleNumber = _random.Pick(left.Where(s => s != previous).ToList());
                left.Remove(house.StyleNumber);
                previous = house.StyleNumber;
            }
        }

        private void BuildSide(bool isStreetOnNorth) {
            // Соседние дома не повторяют схему друг друга
            List<HouseScheme> schemes = new() { HouseScheme.OneBedroom, HouseScheme.TwoBedrooms, HouseScheme.CentralCorridor };
            if (!isStreetOnNorth) {
                schemes.Add(HouseScheme.TwoStoreys);
            }

            HouseScheme? previous = null;
            int x = StreetStart + _random.Range(0, 5);
            bool isWideGap = _random.Chance(0.5f);
            int setback = -1;
            bool hasCanopy = _random.Chance(0.5f);
            while (true) {
                HouseScheme scheme = _random.Pick(schemes.Where(s => s != previous).ToList());
                // Хотя бы один двухэтажный дом на улице есть всегда, и недалеко от её середины
                if (!isStreetOnNorth && x > Road.center.x - LastChanceDistance && _plan.Houses.All(h => h.Plan.Upper == null)) {
                    scheme = HouseScheme.TwoStoreys;
                }

                HousePlan house = _houses.Generate(scheme, isStreetOnNorth);
                if (x + house.Size.x > StreetEnd) {
                    return;
                }

                setback = _random.Pick(Enumerable.Range(0, MaxSetback + 1).Where(s => s != setback).ToList());
                int y = isStreetOnNorth ? Road.yMin + 1 - SidewalkDepth - SouthYard - setback - house.Size.y : Road.yMax - 1 + SidewalkDepth + NorthYard + setback;
                PlacedHouse placed = new() { Plan = house, Position = new Vector2Int(x, y), IsStreetOnNorth = isStreetOnNorth, Setback = setback, HasCanopy = hasCanopy };
                _plan.Houses.Add(placed);
                foreach (PassagePlan entrance in house.Passages.Where(p => p.IsEntrance)) {
                    AddPath(placed, entrance);
                }

                previous = scheme;
                hasCanopy = !hasCanopy;
                Vector2Int gap = isWideGap ? WideGap : NarrowGap;
                isWideGap = !isWideGap;
                x += house.Size.x + _random.Range(gap.x, gap.y);
            }
        }

        // Дорожка от тротуара до порога, к мастерской — такая же
        private void AddPath(PlacedHouse house, PassagePlan entrance) {
            int x = house.Position.x + entrance.Area.xMin - (PathWidth - entrance.Area.width) / 2;
            int length = (house.IsStreetOnNorth ? SouthYard : NorthYard) + house.Setback;
            _plan.Sidewalks.Add(new RectInt(x, house.IsStreetOnNorth ? house.Area.yMax : house.Area.yMin - length, PathWidth, length));
        }

        // Переход ближе к середине улицы и не напротив калиток
        private void AddCrossing() {
            int middle = Mathf.RoundToInt(Road.center.x) - CrossingWidth / 2;
            List<int> free = Enumerable.Range(middle - 40, 80).Where(c => IsAwayFromPaths(c - 1, CrossingWidth + 2)).ToList();
            int x = _random.Pick(free.OrderBy(c => Mathf.Abs(c - middle)).Take(12).ToList());
            _plan.Crossings.Add(new RectInt(x, Road.yMin + 1, CrossingWidth, Road.height - 2));
            Add(FurnitureType.RoadSign, x - 1, Road.yMax);
            Add(FurnitureType.RoadSign, x + CrossingWidth, Road.yMin - 1);
        }

        // На границах участков, вдоль домов: столб высокий, перед домом он режет окна, а у дороги перечёркивает её
        private void AddPoles() {
            List<PlacedHouse> houses = _plan.Houses.Where(h => !h.IsStreetOnNorth).OrderBy(h => h.Position.x).ToList();
            for (int i = 1; i < houses.Count; i++) {
                TryAddAwayFromPaths(FurnitureType.PowerPole, (houses[i - 1].Area.xMax + houses[i].Area.xMin) / 2, Road.yMax + 1);
            }
        }

        // По обеим сторонам дороги в шахматном порядке
        private void AddLampposts() {
            for (int x = Road.xMin + 6; x < Road.xMax; x += LampsDistance) {
                TryAddAwayFromPaths(FurnitureType.Lamppost, x + _random.Range(-2, 2), Road.yMax);
                TryAddAwayFromPaths(FurnitureType.Lamppost, x + LampsDistance / 2 + _random.Range(-2, 2), Road.yMin - 1);
            }
        }

        // Напротив калитки ничего не стоит: сдвигаем вещь вбок
        private bool TryAddAwayFromPaths(FurnitureType type, int x, int y, FurniturePlan neighbour = null) {
            for (int shift = 0; shift < 12; shift++) {
                RectInt area = new FurniturePlan { Type = type, Position = new Vector2Int(x + shift, y) }.Footprint;
                RectInt around = new(area.xMin - SidewalkGap, y - SidewalkDepth, area.width + 2 * SidewalkGap, 2 * SidewalkDepth);
                bool isFree = IsAwayFromPaths(area.xMin, area.width) && !_plan.Objects.Any(o => o != neighbour && o.Type != FurnitureType.Bush && o.Footprint.Overlaps(around));
                if (isFree && TryAdd(type, x + shift, y, true)) {
                    return true;
                }
            }

            return false;
        }

        private bool IsAwayFromPaths(int x, int width) {
            return _plan.Sidewalks.Where(s => s.width < Road.width).All(p => x + width < p.xMin || x > p.xMax);
        }

        // Одна общая площадка с баком на всю улицу, на другой стороне — вынесенные к дороге вещи
        private void AddLitter() {
            bool isNorth = _random.Chance(0.5f);
            AddGroup(isNorth ? Road.yMax + 1 : Road.yMin - 2, FurnitureType.GarbageContainer, FurnitureType.GarbageBin);
            AddGroup(isNorth ? Road.yMin - 2 : Road.yMax + 1, FurnitureType.HumanCrate, FurnitureType.HumanCrate);
        }

        private void AddGroup(int y, params FurnitureType[] types) {
            int x = _random.Range(StreetStart, StreetEnd - 20);
            FurniturePlan previous = null;
            foreach (FurnitureType type in types) {
                if (TryAddAwayFromPaths(type, x, y, previous)) {
                    previous = _plan.Objects[^1];
                    x = previous.Footprint.xMax;
                }
            }
        }

        // Между домами и во дворах. Крона может заходить на край крыши, но не закрывает фасад и дорогу
        private void AddTrees() {
            const int attempts = 1500, distance = 9;
            List<Vector2Int> trees = new();
            for (int i = 0; i < attempts; i++) {
                Vector2Int cell = new(_random.Range(Area.xMin + 5, Area.xMax - 7), _random.Range(Area.yMin + 2, Area.yMax - 8));
                RectInt crown = new(cell.x - 4, cell.y, 10, 14);
                RectInt behind = new(cell.x - 4, cell.y - 1, 10, TrunkHeight);
                bool isCovering = crown.Overlaps(Road) || _plan.Objects.Any(o => o.Type != FurnitureType.Bush && o.Footprint.Overlaps(behind)) || _plan.Houses.Any(h => crown.Overlaps(GetFacade(h)) || crown.Overlaps(GetRoof(h))) ||
                                  _plan.Sidewalks.Any(s => s.Contains(cell) || s.Contains(cell + Vector2Int.one)) ||
                                  _plan.Fences.Any(f => f.Area.Overlaps(new RectInt(cell.x, cell.y - 1, 2, 4)));
                if (isCovering || trees.Any(t => (t - cell).sqrMagnitude < distance * distance)) {
                    continue;
                }

                if (TryAdd(FurnitureType.RegularTree, cell.x, cell.y)) {
                    trees.Add(cell);
                }
            }
        }

        private static RectInt GetFacade(PlacedHouse house) => new(house.Area.xMin, house.Area.yMin - 1, house.Area.width, RoofHeight + house.Lift);

        private static RectInt GetRoof(PlacedHouse house) {
            return new RectInt(house.Area.xMin + CrownOverRoof, house.Area.yMin, house.Area.width - 2 * CrownOverRoof, house.Area.height + RoofHeight + house.Lift);
        }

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
