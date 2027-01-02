using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    // Дорожки от каждой двери до улицы или проезда, лавки и урны у крылец
    public class DoorPathPlanner {
        private const int PathWidth = 4, MaxPathLength = 60;
        private const float PavedPath = 1.6f;

        private readonly Random _random;
        private readonly DistrictPlan _plan;

        public DoorPathPlanner(Random random, DistrictPlan plan) {
            _random = random;
            _plan = plan;
        }

        // Лавка и урна у стены по сторонам крыльца
        public void AddPorchThings(PlacedHouse shop, RectInt door) {
            const int gap = 3;
            int x = shop.Position.x + door.xMin, y = shop.Area.yMin - (shop.Plan.IsApartments ? 3 : 1);
            bool isMirrored = _random.Chance(0.5f);
            int Beside(FurnitureType type, bool isLeft) => isLeft ? x - gap - FurnitureShapes.Get(type).Width : x + door.width + gap;
            TryAdd(FurnitureType.Bench, Beside(FurnitureType.Bench, isMirrored), y);
            if (_random.Chance(0.5f)) {
                TryAdd(FurnitureType.StreetBin, Beside(FurnitureType.StreetBin, !isMirrored), y);
            }
        }

        // От двери вдоль фасада, а за углом или перед ним — к самой близкой дороге
        private bool TryAddPathAround(PlacedHouse shop, PassagePlan entrance) {
            const int gap = 3, half = PathWidth / 2;
            int doorX = shop.Position.x + entrance.Area.xMin + 1, front = shop.Area.yMin - gap;
            var ways = new[] { shop.Area.xMin - gap, shop.Area.xMax + gap - 1 }.SelectMany(x => new[] { 1, -1 }.Select(up => (x, up, length: GetDistanceToRoad(new Vector2Int(x, front), up, shop.IsStreetOnNorth && up > 0))));
            foreach ((int x, int up, int length) in ways.Where(w => w.length < MaxPathLength).OrderBy(w => w.length)) {
                int end = front + up * length;
                RectInt across = new() { min = new Vector2Int(Mathf.Min(x, doorX) - half, front - half), max = new Vector2Int(Mathf.Max(x, doorX) + half, front + half) };
                RectInt along = new() { min = new Vector2Int(x - half, Mathf.Min(front - half, end)), max = new Vector2Int(x + half, Mathf.Max(front + half, end)) };
                List<Vector2Int> cells = across.GetCells().Concat(along.GetCells()).Where(c => !_plan.RoadCells.Contains(c) && !_plan.Paths.Contains(c)).Distinct().ToList();
                if (!cells.All(c => _plan.IsOpen(c) && !IsBehindFence(shop, c))) {
                    continue;
                }

                // Угол срезают
                float side = Mathf.Sign(x - doorX);
                _plan.AddTrail(new List<Vector2> { new(doorX - 0.5f, front + 2), new(doorX - 0.5f, front + 0.5f), new(x - side * 3f, front), new(x - side, front + up), new(x, front + up * 3f), new(x, end + up * 2) }, TrailLine.Narrow, true);
                _plan.Paths.UnionWith(cells);
                return true;
            }

            return false;
        }

        // Улица может лежать уже за краем клетки, тогда дорожка уходит за край
        private int GetDistanceToRoad(Vector2Int from, int up, bool canLeave) {
            return Enumerable.Range(0, MaxPathLength).Where(i => _plan.RoadCells.Contains(from + Vector2Int.up * (up * i)) || canLeave && !_plan.Area.Contains(from + Vector2Int.up * (up * i))).DefaultIfEmpty(MaxPathLength).First();
        }

        // Участок чужой школы или детского сада
        private bool IsBehindFence(PlacedHouse house, Vector2Int cell) => _plan.Houses.Any(h => h != house && h.Plan.IsPublic && h.Grounds.Contains(cell));

        // Дорожка от улицы до порога, к мастерской — такая же
        public void AddPaths(PlacedHouse house) {
            if (house.Plan.IsShop && house.IsStreetOnNorth) {
                TryAddPathAround(house, house.Plan.Passages.First(p => p.IsEntrance));
                return;
            }

            List<PassagePlan> entrances = house.Plan.Passages.Where(p => p.IsEntrance).ToList();
            // Общая дорожка соединяет подъезды, поэтому к дороге спускаются только там, где она близко
            if (house.Plan.IsApartments && !house.Plan.IsEndOn && !house.IsStreetOnNorth && entrances.Count > 1) {
                const int near = 12;
                Dictionary<PassagePlan, int> distances = entrances.ToDictionary(e => e, e => GetDistanceToRoad(new Vector2Int(house.Position.x + e.Area.xMin, house.Area.yMin - 1), -1, true));
                int nearest = distances.Values.Min();
                foreach (PassagePlan far in entrances.Where(e => distances[e] > Mathf.Max(near, nearest)).ToList()) {
                    entrances.Remove(far);
                    Vector2 door = house.Position + far.Area.center - Vector2.one / 2f;
                    _plan.AddTrail(new List<Vector2> { door + Vector2.down, new(door.x, house.Area.yMin - CommonGroundPlanner.FootwayDistance - CommonGroundPlanner.FootwayHalfWidth + PavedPath - 0.05f) }, PavedPath, true);
                    _plan.Paths.UnionWith(new RectInt(house.Position.x + far.Area.xMin - 1, house.Area.yMin - PathWidth, PathWidth, PathWidth).GetCells().Where(_plan.IsFree).ToList());
                }
            }

            foreach (PassagePlan entrance in entrances) {
                int x = house.Position.x + entrance.Area.xMin - (PathWidth - entrance.Area.width) / 2;
                int front = house.Area.yMin;
                // Вбок от крыльца частного дома дорожка идёт ниже ступеней, иначе они её перегородили бы
                const int belowSteps = 2;
                bool isAside = house.Plan.IsPrivate && house.Street is Side.West or Side.East;
                int drop = isAside && IsWayClear(house, new RectInt(x, front - PathWidth - belowSteps, PathWidth, PathWidth)) ? belowSteps : 0;
                // От боковой двери прямо от стены, от магазина в торце — туда же, куда подъезды
                bool isSide = entrance.Outside is Side.West or Side.East;
                RectInt start = entrance.Outside switch {
                    Side.North => new RectInt(x, house.Area.yMax, PathWidth, PathWidth),
                    Side.South => new RectInt(x, front - PathWidth - drop, PathWidth, PathWidth),
                    _ => new RectInt(entrance.Outside == Side.West ? house.Area.xMin - PathWidth : house.Area.xMax, house.Position.y + entrance.Area.yMin - (PathWidth - entrance.Area.height) / 2, PathWidth, PathWidth)
                };
                Vector2 first = start.center - Vector2.one / 2f;
                Vector2 door = entrance.Outside switch {
                    Side.North => new Vector2(first.x, start.yMin),
                    Side.South => new Vector2(first.x, start.yMax - 1 + drop),
                    _ => new Vector2(entrance.Outside == Side.West ? start.xMax - 1 : start.xMin, first.y)
                };
                Vector2Int step = (isSide || house.Plan.IsApartments && !house.Plan.IsEndOn ? entrance.Outside : house.Street).GetDirection();
                List<Vector2Int> cells = start.GetCells().ToList();
                for (int i = 1; i < MaxPathLength; i++) {
                    List<Vector2Int> row = new RectInt(start.position + step * i, start.size).GetCells().Where(c => !cells.Contains(c)).ToList();
                    if (row.All(c => !_plan.Area.Contains(c))) {
                        _plan.AddTrail(new List<Vector2> { door, first, first + (Vector2)step * (i + PathWidth) }, house.Plan.IsPrivate ? TrailLine.Narrow : PavedPath, true);
                        break;
                    }

                    if (row.Any(c => !_plan.Area.Contains(c) || IsBehindFence(house, c) || _plan.IsBuilt(c) && !_plan.RoadCells.Contains(c) && !_plan.Paths.Contains(c))) {
                        cells.Clear();
                        break;
                    }

                    // На повороте проезда дорожка упирается в асфальт только серединой
                    if (row.All(c => _plan.RoadCells.Contains(c) || _plan.Paths.Contains(c)) || !house.Plan.IsPrivate && _plan.RoadCells.Contains(Vector2Int.RoundToInt(start.center - Vector2.one / 2f) + step * (i + 1))) {
                        // До самого асфальта: обочина не ровная
                        _plan.AddTrail(new List<Vector2> { door, first, first + (Vector2)step * (i + PathWidth) }, house.Plan.IsPrivate ? TrailLine.Narrow : PavedPath, true);
                        break;
                    }

                    cells.AddRange(row);
                }

                _plan.Paths.UnionWith(cells);
                if (cells.Count > 0) {
                    _plan.Paths.UnionWith(new RectInt(x, front - drop, PathWidth, drop).GetCells());
                    continue;
                }

                if (!entrance.IsToShop && !house.Plan.IsApartments) {
                    if (house.Plan.IsPrivate) {
                        _plan.Paths.UnionWith(start.GetCells().Where(_plan.IsFree).ToList());
                    }

                    continue;
                }

                // Обходить есть что только спереди. Порог в любом случае свободен
                if (entrance.Outside != Side.South || !TryAddPathAround(house, entrance)) {
                    _plan.Paths.UnionWith(start.GetCells().Where(_plan.IsFree).ToList());
                }
            }

            if (house.Plan.IsApartments) {
                CommonGroundPlanner.AddFootway(_plan, house);
            }

            // Перед супермаркетом замощено от угла до угла
            if (house.Plan.IsSupermarket) {
                const float depth = 2.5f;
                float y = house.Area.yMin - depth - 0.5f;
                _plan.AddTrail(new List<Vector2> { new(house.Area.xMin + depth, y), new(house.Area.xMax - 1 - depth, y) }, depth, true);
                _plan.Paths.UnionWith(new RectInt(house.Area.xMin, house.Area.yMin - 5, house.Area.width, 5).GetCells().Where(_plan.IsFree).ToList());
            }
        }

        // Прямая дорожка отсюда вбок дойдёт до дороги или до края клетки
        private bool IsWayClear(PlacedHouse house, RectInt start) {
            Vector2Int step = house.Street == Side.West ? Vector2Int.left : Vector2Int.right;
            for (int i = 0; i < MaxPathLength; i++) {
                List<Vector2Int> cells = new RectInt(start.position + step * i, start.size).GetCells().ToList();
                if (i > 0 && (cells.All(c => !_plan.Area.Contains(c)) || cells.All(_plan.RoadCells.Contains))) {
                    return true;
                }

                if (cells.Any(c => c.y < _plan.Area.yMin || IsBehindFence(house, c) || _plan.IsBuilt(c) && !_plan.RoadCells.Contains(c) && !_plan.Paths.Contains(c))) {
                    return false;
                }
            }

            return false;
        }

        // Мимо стоянки от тротуара до мощёной полосы у входа
        public void AddMarketWay(PlacedHouse market) {
            const int gap = 4, under = 2;
            RectInt lot = _plan.Lots.Where(l => l.yMax <= market.Area.yMin && l.xMin < market.Area.xMax && l.xMax > market.Area.xMin).OrderByDescending(l => l.yMax).FirstOrDefault();
            if (lot.width == 0) {
                return;
            }

            int front = market.Area.yMin - gap + 1;
            foreach (int x in new[] { lot.xMin - gap, lot.xMax + gap - 1 }.OrderBy(_ => _random.Next())) {
                int bottom = Enumerable.Range(1, MaxPathLength + lot.height).Select(i => front - i).FirstOrDefault(y => y < lot.yMin && _plan.RoadCells.Contains(new Vector2Int(x, y)));
                int near = Mathf.Clamp(x, market.Area.xMin + 1, market.Area.xMax - 2);
                List<Vector2Int> cells = new RectInt(x - 1, bottom, 3, front - bottom + 2).GetCells().Concat(new RectInt(Mathf.Min(x, near), front - 1, Mathf.Abs(x - near) + 1, 3).GetCells()).ToList();
                if (bottom <= 0 || !cells.All(c => _plan.IsWalkable(c) && !_plan.Lots.Any(l => l.Contains(c)))) {
                    continue;
                }

                _plan.AddTrail(new List<Vector2> { new(near, front), new(x, front), new(x, bottom - under) }, PavedPath, true);
                _plan.Paths.UnionWith(cells.Where(c => !_plan.RoadCells.Contains(c)));
                return;
            }
        }

        private bool TryAdd(FurnitureType type, int x, int y) {
            FurniturePlan item = new() { Type = type, Position = new Vector2Int(x, y) };
            if (!_plan.IsFree(item.Footprint) || type != FurnitureType.RegularTree && _plan.IsTouchingPavilion(item.Drawn)) {
                return false;
            }

            _plan.AddObject(item);
            return true;
        }
    }
}
