using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    // Двор пятиэтажки: проезд вдоль подъездов до ближайшей улицы, карман с машинами и детская площадка напротив дома
    public class CourtyardPlanner {
        // Проезд в четыре метра, до подъездов остаются лавочки и палисадник
        private const float DriveWidth = 8f, PocketWidth = 7f;
        private const int DriveDistance = 10, HalfDrive = 5, PocketShift = 5;
        // Колеи грунтовки, до которых доходит асфальт
        private const float DirtRutsWidth = 2.7f;
        private const int MaxOrders = 5;
        private readonly HashSet<string> _orders = new();
        private const int MaxExit = 90, OutsideMap = 8;
        private const int CarPlace = 11, MaxCars = 4, CarColors = 5;
        private const float CarChance = 0.65f;

        private const int PlaygroundGap = 3, BenchGap = 5, FrontRowDepth = 8, MaxPlaygroundDistance = 34;
        private static readonly Vector2Int BigPlayground = new(30, 16), SmallPlayground = new(20, 16);
        private static readonly FurnitureType[] Cars = { FurnitureType.CarSedan, FurnitureType.CarHatchback };

        private readonly Random _random;
        private readonly DistrictPlan _plan;
        private readonly Dictionary<PlacedHouse, RoadLine> _pockets = new();

        public CourtyardPlanner(Random random, DistrictPlan plan) {
            _random = random;
            _plan = plan;
        }

        // Пусто, если улица проходит у самых подъездов или выехать некуда
        public List<RoadLine> AddDrive(PlacedHouse house) {
            RectInt area = house.Area;
            int y = area.yMin - DriveDistance;
            List<RoadLine> roads = new();
            if (!IsClear(new RectInt(area.xMin, y - HalfDrive, area.width, HalfDrive * 2)) || FindDrive(area, y) is not { } points) {
                return roads;
            }

            roads.Add(new RoadLine { Points = points, Width = DriveWidth, IsDrive = true, Name = house.StreetName });
            int count = Mathf.Min(MaxCars, (area.width - 14) / CarPlace);
            int start = area.xMin + _random.Range(7, area.width - 7 - count * CarPlace), pocketY = y - PocketShift;
            if (IsClear(new RectInt(start - 3, pocketY - 5, count * CarPlace + 6, 5))) {
                RoadLine pocket = new() { Points = new List<Vector2> { new(start, pocketY), new(start + count * CarPlace, pocketY) }, Width = PocketWidth, IsDrive = true, Name = house.StreetName };
                _pockets[house] = pocket;
                roads.Add(pocket);
            }

            return roads;
        }

        // Стоят не вплотную и не все места заняты
        public void AddCars(PlacedHouse house) {
            if (!_pockets.TryGetValue(house, out RoadLine pocket)) {
                return;
            }

            Vector2Int start = Vector2Int.RoundToInt(pocket.Points[0]);
            int places = Mathf.RoundToInt((pocket.Points[1].x - start.x) / CarPlace), always = _random.Next(places);
            // Одинаковых машин рядом нет
            List<(FurnitureType type, int color)> left = Cars.SelectMany(type => Enumerable.Range(0, CarColors).Select(color => (type, color))).ToList();
            for (int i = 0; i < places; i++) {
                if (i == always || _random.Chance(CarChance)) {
                    (FurnitureType type, int color) = _random.Pick(left);
                    left.Remove((type, color));
                    _plan.AddObject(new FurniturePlan { Type = type, Position = new Vector2Int(start.x + i * CarPlace + _random.Range(0, 1), start.y - 3), IsMirrored = _random.Chance(0.4f), View = color });
                }
            }
        }

        // В заднем ряду высокое и лавочка лицом к песочнице, в переднем низкое: оно ничего не закрывает
        public void AddPlayground(PlacedHouse house) {
            FurnitureType[] tall = { FurnitureType.Swing, FurnitureType.Slide, FurnitureType.ClimbingArch };
            foreach (Vector2Int size in new[] { BigPlayground, SmallPlayground }) {
                if (FindPlayground(house, size) is not { } place) {
                    continue;
                }

                _plan.Playgrounds.Add(place);
                bool isBig = size == BigPlayground, isMirrored = _random.Chance(0.5f);
                int x = 0, back = FrontRowDepth, entrance = 0;
                List<Vector2> walked = new();
                List<FurnitureType> row;
                string order;
                // В соседних дворах порядок разный
                do {
                    row = tall.OrderBy(_ => _random.Next()).Take(isBig ? 3 : 2).ToList();
                    order = string.Join(" ", isMirrored ? Enumerable.Reverse(row) : row);
                } while (_orders.Contains(order) && _orders.Count < MaxOrders);

                _orders.Add(order);
                int bench = isBig ? _random.Range(0, 1) : 0;
                for (int i = 0; i < row.Count; i++) {
                    int width = FurnitureShapes.Get(row[i]).Width, y = back + _random.Range(0, 1);
                    FurniturePlan item = Add(place, row[i], x, y, isMirrored);
                    item.IsMirrored = row[i] == FurnitureType.Slide && _random.Chance(0.5f);
                    AddBareGround(item);
                    walked.Add(new Vector2(GetX(place, x + width / 2f - 0.5f, isMirrored), place.yMin + back - 1.6f + _random.Range(-0.5f, 0.3f)));
                    x += width;
                    if (i == row.Count - 1) {
                        break;
                    }

                    if (i == bench) {
                        Add(place, FurnitureType.Bench, x + 1, back + 1, isMirrored);
                        x += BenchGap;
                    } else {
                        entrance = x + 1;
                        x += PlaygroundGap;
                    }
                }

                int shift = _random.Range(isBig ? -6 : -3, isBig ? 6 : 3);
                Add(place, FurnitureType.Sandbox, size.x / 2 - 2 + shift, _random.Range(0, 1), isMirrored);
                if (isBig) {
                    int rack = shift > 0 ? _random.Range(0, 1) : size.x - 6 - _random.Range(0, 1);
                    Add(place, FurnitureType.CarpetRack, rack, _random.Range(0, 2), isMirrored);
                }

                walked = walked.OrderBy(p => p.x).ToList();
                AddTrail(walked);
                // На маленькой площадке входят с краю
                AddEntrance(place, Mathf.RoundToInt(GetX(place, isBig ? entrance : -1, isMirrored)), walked);
                return;
            }
        }

        private static float GetX(RectInt place, float x, bool isMirrored) => isMirrored ? place.xMax - 1 - x : place.xMin + x;

        private FurniturePlan Add(RectInt place, FurnitureType type, int x, int y, bool isMirrored) {
            int left = isMirrored ? place.xMax - x - FurnitureShapes.Get(type).Width : place.xMin + x;
            FurniturePlan item = new() { Type = type, Position = new Vector2Int(left, place.yMin + y) };
            _plan.AddObject(item);
            return item;
        }

        // Под качелями и там, где съезжают с горки, трава не растёт
        private void AddBareGround(FurniturePlan item) {
            Vector2 start = item.Position;
            if (item.Type == FurnitureType.Swing) {
                AddTrail(new List<Vector2> { start + new Vector2(1.2f, 1.1f), start + new Vector2(3.8f, 1.3f) });
            } else if (item.Type == FurnitureType.Slide) {
                AddTrail(new List<Vector2> { start + new Vector2(item.IsMirrored ? 0.6f : 6.4f, 0f), start + new Vector2(item.IsMirrored ? -0.8f : 7.8f, -0.2f) });
            }
        }

        // От проезда или дорожки сверху до вытоптанного, в обход стоящих машин
        private void AddEntrance(RectInt place, int x, List<Vector2> walked) {
            int top = place.yMin + FrontRowDepth;
            while ((top < place.yMax || _plan.IsFree(new Vector2Int(x, top))) && top < place.yMax + MaxPlaygroundDistance) {
                top++;
            }

            if (!_plan.RoadCells.Contains(new Vector2Int(x, top))) {
                return;
            }

            List<FurniturePlan> cars = _plan.Objects.Where(o => Cars.Contains(o.Type) && Mathf.Abs(o.Position.y - top) < 6).ToList();
            int end = Enumerable.Range(x - 8, 17).OrderBy(c => Mathf.Abs(c - x))
                .Where(c => !cars.Any(o => c > o.Footprint.xMin - 2 && c < o.Footprint.xMax + 1) && Enumerable.Range(c - 2, 5).All(n => _plan.RoadCells.Contains(new Vector2Int(n, top))))
                .Append(x).First();
            Vector2 inside = walked.OrderBy(p => Mathf.Abs(p.x - x)).First();
            float middle = place.yMin + FrontRowDepth + 3f;
            AddTrail(new List<Vector2> { new(end, top + 0.5f), new(Mathf.Lerp(end, x, 0.6f), Mathf.Lerp(top, middle, 0.5f)), new(x, middle), new(x + 0.3f, inside.y + 1.2f), inside });
        }

        private void AddTrail(List<Vector2> points) {
            _plan.Trails.Add(points);
            for (int i = 1; i < points.Count; i++) {
                int steps = Mathf.CeilToInt(Vector2.Distance(points[i - 1], points[i]) * 2f);
                for (int step = 0; step <= steps; step++) {
                    Vector2Int cell = Vector2Int.RoundToInt(Vector2.Lerp(points[i - 1], points[i], step / (float)Mathf.Max(1, steps)));
                    _plan.Paths.UnionWith(new RectInt(cell - Vector2Int.one, Vector2Int.one * 3).GetCells().Where(c => _plan.Area.Contains(c) && !_plan.RoadCells.Contains(c)));
                }
            }
        }

        private RectInt? FindPlayground(PlacedHouse house, Vector2Int size) {
            int top = house.Area.yMin - DriveDistance - (_pockets.ContainsKey(house) ? PocketShift + 5 : HalfDrive) - size.y;
            for (int y = top; y > top - MaxPlaygroundDistance; y -= 2) {
                List<int> places = Enumerable.Range(house.Area.xMin, house.Area.width - size.x + 1).Where(x => IsPlaygroundFree(new RectInt(x, y, size.x, size.y))).ToList();
                if (places.Count > 0) {
                    return new RectInt(_random.Pick(places), y, size.x, size.y);
                }
            }

            return null;
        }

        private bool IsPlaygroundFree(RectInt area) {
            RectInt wide = new(area.position - Vector2Int.one, area.size + Vector2Int.one * 2);
            return !_plan.Houses.Any(h => h.Plot.Overlaps(wide) || h.Drawn.Overlaps(wide)) && _plan.IsFree(wide);
        }

        private bool IsClear(RectInt area) {
            return area.xMin >= _plan.Area.xMin && area.xMax <= _plan.Area.xMax && area.yMin >= _plan.Area.yMin && !_plan.Houses.Any(h => h.Drawn.Overlaps(area)) &&
                   !area.GetCells().Any(_plan.RoadCells.Contains);
        }

        // Вдоль дома и дальше самым коротким путём: прямо, вниз или вверх мимо угла дома
        private List<Vector2> FindDrive(RectInt area, int y) {
            List<List<Vector2>> found = new();
            foreach (int side in new[] { -1, 1 }) {
                Vector2 far = new(side < 0 ? area.xMax - 5 : area.xMin + 4, y);
                Vector2Int corner = new(side < 0 ? area.xMin - 8 : area.xMax + 7, y);
                if (FindExit(corner, new Vector2Int(side, 0)) is { } straight) {
                    found.Add(new List<Vector2> { far, straight });
                }

                foreach (int turn in new[] { -1, 1 }) {
                    if (_plan.Area.Contains(corner) && FindExit(corner, new Vector2Int(0, turn)) is { } end) {
                        found.Add(new List<Vector2> { far }.Concat(GetTurn(corner, side, turn)).Append(end).ToList());
                    }
                }
            }

            return found.OrderBy(CityCurve.GetLength).FirstOrDefault();
        }

        // Четверть круга, по которой проезд сворачивает за угол дома
        private static IEnumerable<Vector2> GetTurn(Vector2 corner, int side, int turn) {
            const float radius = 7f;
            const int parts = 8;
            for (int i = 0; i <= parts; i++) {
                float angle = Mathf.PI / 2f * i / parts;
                yield return corner + new Vector2(-side * radius * (1f - Mathf.Sin(angle)), turn * radius * (1f - Mathf.Cos(angle)));
            }
        }

        private Vector2? FindExit(Vector2Int from, Vector2Int step) {
            for (int i = 0; i < MaxExit; i++) {
                Vector2Int cell = from + step * i;
                if (!_plan.Area.Contains(cell)) {
                    return cell + step * OutsideMap;
                }

                if (_plan.Houses.Any(h => h.Drawn.Overlaps(new RectInt(cell - Vector2Int.one * HalfDrive, Vector2Int.one * (HalfDrive * 2))))) {
                    return null;
                }

                foreach (RoadLine road in _plan.Roads) {
                    // На улицу выезжают до её середины, а грунтовку асфальт только касается
                    float reach = road.IsPaved ? 1f : DirtRutsWidth + DriveWidth / 2f;
                    if (CityCurve.GetNearest(road.Points, cell).distance <= reach) {
                        return i > HalfDrive ? cell : null;
                    }
                }
            }

            return null;
        }
    }
}
