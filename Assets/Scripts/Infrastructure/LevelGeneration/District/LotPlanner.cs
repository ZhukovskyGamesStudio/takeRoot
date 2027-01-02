using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    // Большие стоянки с рядами машин
    public class LotPlanner {
        // Ширина колонны стоянки: два ряда машин и проезд
        private const int LotColumn = 34;

        private readonly Random _random;
        private readonly DistrictPlan _plan;
        private readonly RoadsPlanner _roads;

        public LotPlanner(Random random, DistrictPlan plan, RoadsPlanner roads) {
            _random = random;
            _plan = plan;
            _roads = roads;
        }

        public void Add(CityBuilding building) {
            const int stall = 6, minRows = 30, aside = 4, columnWidth = LotColumn, laneMargin = 1;
            const float carChance = 0.85f;
            RectInt lot = new(Vector2Int.RoundToInt(_plan.ToLocal(building.Area.min)), building.Area.size * CityCells.TilesPerMeter);
            RectInt wide = new(lot.position - Vector2Int.one * 2, lot.size + Vector2Int.one * 4);
            if (wide.GetCells().Any(c => !_plan.Owns(c) || _plan.RoadCells.Contains(c)) || _plan.Houses.Any(h => h.Drawn.Overlaps(wide) || h.Grounds.Overlaps(wide))) {
                return;
            }

            if (FindLotEntry(lot) is not { } entry) {
                return;
            }

            (int columns, int margin) = GetLotColumns(lot);
            (Vector2 from, Vector2 to) = entry;
            int connection = columns > 1 ? stall : 0;
            _plan.Lots.Add(lot);
            _plan.RoadCells.UnionWith(lot.GetCells());
            _roads.Add(new RoadLine { Points = new List<Vector2> { from, to }, Width = CourtyardPlanner.DriveWidth, IsDrive = true, IsPocket = true });
            int half = aside + laneMargin;
            FurniturePlan previous = null;
            if (lot.height >= minRows && _random.Chance(0.5f)) {
                ParkInRows();
                return;
            }

            foreach (int left in Enumerable.Range(0, columns).Select(i => lot.xMin + margin + i * columnWidth).SelectMany(c => new[] { c + 1, c + columnWidth - 11 })) {
                for (int row = lot.yMin + 2 + connection; row + stall <= lot.yMax; row += stall) {
                    _plan.Markings.Add(new Rect(left - 0.5f, row - 1.2f, 11f, CourtyardPlanner.LineWidth));
                    if (_random.Chance(carChance)) {
                        previous = CityCars.CreateAcross(_random, new Vector2Int(left + 1, row), previous);
                        previous.IsMirrored = _random.Chance(0.5f);
                        _plan.AddObject(previous);
                    }
                }

                int last = (lot.height - 2 - connection) / stall * stall + lot.yMin + 2 + connection;
                _plan.Markings.Add(new Rect(left - 0.5f, last - 1.2f, 11f, CourtyardPlanner.LineWidth));
            }

            // Два ряда вдоль экрана, посередине проезд. Напротив въезда мест нет
            void ParkInRows() {
                const int place = 5, length = 10, side = 2, overRoof = 3, carLength = 8;
                int count = (lot.width - 2 * side) / place, first = lot.xMin + (lot.width - count * place) / 2;
                foreach (bool isUpper in new[] { true, false }) {
                    bool isEntry = to.y > from.y == isUpper;
                    int y = isUpper ? lot.yMax - overRoof - carLength : lot.yMin + 1, line = isUpper ? lot.yMax - length - 2 : lot.yMin;
                    for (int i = 0; i <= count; i++) {
                        int x = first + i * place;
                        bool isLeft = i > 0 && !IsAtEntry(x - place), isRight = i < count && !IsAtEntry(x);
                        if (isLeft || isRight) {
                            _plan.Markings.Add(new Rect(x - 0.6f, line, CourtyardPlanner.LineWidth, length));
                        }

                        if (isRight && _random.Chance(carChance)) {
                            previous = CityCars.CreateParked(_random, new Vector2Int(x, y), isUpper, previous);
                            _plan.AddObject(previous);
                        }
                    }

                    bool IsAtEntry(int x) => isEntry && x < from.x + half + 1 && x + place > from.x - half;
                }
            }
        }

        // Город уже провёл въезд и выезд: напротив них мест нет. Широкая стоянка — два ряда вдоль экрана, узкая — по ряду с каждого бока
        public void AddReady(RectInt building, List<CityDrive> exits) {
            const int place = 5, stall = 6, length = 10, side = 2, overRoof = 3, carLength = 8;
            const float carChance = 0.8f, toCars = 1f;
            RectInt lot = new(Vector2Int.RoundToInt(_plan.ToLocal(building.min)), building.size * CityCells.TilesPerMeter);
            List<List<Vector2>> ways = exits.Select(e => e.Points.Select(_plan.ToLocal).ToList()).ToList();
            _plan.Lots.Add(lot);
            _plan.RoadCells.UnionWith(lot.GetCells());
            FurniturePlan previous = null;
            if (lot.width >= lot.height) {
                int count = (lot.width - 2 * side) / place, first = lot.xMin + (lot.width - count * place) / 2;
                foreach (bool isUpper in new[] { true, false }) {
                    int y = isUpper ? lot.yMax - overRoof - carLength : lot.yMin + 1, line = isUpper ? lot.yMax - length - 2 : lot.yMin;
                    AddRow(count, i => new RectInt(first + i * place, line, place, length), i => new Rect(first + i * place - 0.6f, line, CourtyardPlanner.LineWidth, length), i => CityCars.CreateParked(_random, new Vector2Int(first + i * place, y), isUpper, previous));
                }

                return;
            }

            int rows = (lot.height - 2 * side) / stall, bottom = lot.yMin + (lot.height - rows * stall) / 2 + 1;
            foreach (int left in new[] { lot.xMin + 1, lot.xMax - length - 1 }) {
                AddRow(rows, i => new RectInt(left, bottom + i * stall, length, stall), i => new Rect(left - 0.5f, bottom + i * stall - 1.2f, length + 1f, CourtyardPlanner.LineWidth), i => {
                    FurniturePlan car = CityCars.CreateAcross(_random, new Vector2Int(left + 1, bottom + i * stall), previous);
                    car.IsMirrored = _random.Chance(0.5f);
                    return car;
                });
            }

            void AddRow(int count, System.Func<int, RectInt> getPlace, System.Func<int, Rect> getLine, System.Func<int, FurniturePlan> createCar) {
                bool[] isFree = Enumerable.Range(0, count).Select(i => !ways.Any(w => CityCurve.IsNear(w, getPlace(i).center, CourtyardPlanner.DriveWidth / 2f + Mathf.Min(getPlace(i).width, getPlace(i).height) / 2f + toCars) || w.Any(p => getPlace(i).Contains(Vector2Int.RoundToInt(p))))).ToArray();
                for (int i = 0; i <= count; i++) {
                    if (i > 0 && isFree[i - 1] || i < count && isFree[i]) {
                        _plan.Markings.Add(getLine(i));
                    }

                    if (i < count && isFree[i] && _random.Chance(carChance)) {
                        previous = createCar(i);
                        _plan.AddObject(previous);
                    }
                }
            }
        }

        private static (int columns, int margin) GetLotColumns(RectInt lot) => (lot.width / LotColumn, lot.width % LotColumn / 2);

        // Самый короткий въезд от середины стоянки до асфальта. Дома на пути не сносят
        private (Vector2 from, Vector2 to)? FindLotEntry(RectInt lot) {
            const int maxLane = 60, aside = 4;
            (int columns, int margin) = GetLotColumns(lot);
            RectInt around = new(lot.xMin, lot.yMin - maxLane, lot.width, lot.height + 2 * maxLane);
            List<RectInt> walls = _plan.Houses.Select(h => h.Grounds.width > 0 ? h.Grounds : h.Drawn).Where(around.Overlaps).ToList();
            (Vector2 from, Vector2 to)? best = null;
            foreach ((int x, Vector2Int step) in Enumerable.Range(0, columns).SelectMany(i => new[] { Vector2Int.up, Vector2Int.down }.Select(s => (lot.xMin + margin + i * LotColumn + LotColumn / 2, s)))) {
                Vector2Int start = new(x, step.y > 0 ? lot.yMax : lot.yMin - 1);
                for (int i = 0; i < maxLane; i++) {
                    Vector2Int cell = start + step * i;
                    if (walls.Any(w => w.Overlaps(new RectInt(cell.x - aside, cell.y, 2 * aside, 1)))) {
                        break;
                    }

                    if (!_plan.Roads.Any(r => r.IsPaved && !r.IsPocket && CityCurve.GetNearest(r.Points, cell).distance < 1f)) {
                        continue;
                    }

                    if (best is not { } found || Mathf.Abs(cell.y - lot.center.y) < Mathf.Abs(found.to.y - found.from.y)) {
                        best = (new Vector2(x, lot.center.y), cell);
                    }

                    break;
                }
            }

            return best;
        }
    }
}
