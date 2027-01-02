using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    // Участок школы или детского сада: ограда, у школы поле с беговой дорожкой, у сада площадка с навесом для каждой группы
    public class PublicGroundPlanner {
        private const int Groups = 4, GroupGap = 3, FieldGap = 3;
        private static readonly Vector2Int GroupGround = new(29, 24);
        private static readonly Vector2Int[] Fields = { new(52, 88), new(46, 74), new(40, 60), new(34, 48) };
        private static readonly FurnitureType[] Toys = { FurnitureType.Slide, FurnitureType.Swing, FurnitureType.ClimbingArch, FurnitureType.Slide };

        // От фасада до середины проезда
        public const int DriveDistance = 9;

        // Калитка напротив входа в школу
        private const int GateHalfWidth = 2;

        private const int HedgeGap = 5;

        private readonly Random _random;
        private readonly DistrictPlan _plan;
        private readonly List<int> _gates = new();

        public PublicGroundPlanner(Random random, DistrictPlan plan) {
            _random = random;
            _plan = plan;
        }

        // Возвращает беговую дорожку, если она поместилась
        public RoadLine Plan(PlacedHouse house) {
            RoadLine track = null;
            if (house.Plan.IsSchool) {
                track = AddField(house);
                AddGatePath(house);
            } else {
                AddGroupGrounds(house);
            }

            return track;
        }

        // Последней: в местах, где участок пересекает дорога или тропа, проход
        public void AddFence(PlacedHouse house) {
            RectInt plot = house.Grounds;
            foreach (int y in new[] { plot.yMin, plot.yMax - 1 }) {
                int start = plot.xMin;
                for (int x = plot.xMin; x <= plot.xMax; x++) {
                    bool isGate = y == plot.yMin && _gates.Any(g => Mathf.Abs(g - x) <= GateHalfWidth);
                    bool isBroken = x == plot.xMax || isGate || Enumerable.Range(y - 1, 3).Any(row => !_plan.IsFree(new Vector2Int(x, row)));
                    if (!isBroken) {
                        continue;
                    }

                    if (x > start) {
                        _plan.AddFence(new FencePlan { Area = new RectInt(start, y, x - start, 1), Owner = house });
                    }

                    start = x + 1;
                }
            }

            // Заборы нарисованы только анфас, по бокам живая изгородь: сплошная, от забора до забора, с проёмом только на проезде
            int bush = FurnitureShapes.Get(FurnitureType.Bush).Depth, first = plot.yMin + 1 + plot.height % bush;
            foreach (int x in new[] { plot.xMin, plot.xMax - FurnitureShapes.Get(FurnitureType.Bush).Width }) {
                _plan.AddHedge(x, Enumerable.Range(0, (plot.yMax - 1 - first) / bush).Select(i => first + i * bush), HedgeGap);
            }
        }

        // Асфальтовая площадка для линеек перед входом, вровень с проездом
        public static IEnumerable<RoadLine> CreateSquare(PlacedHouse house) {
            const float halfLength = 21f, overlap = 5f;
            const int rows = 7;
            float x = house.Position.x + house.Plan.Passages.First(p => p.IsEntrance).Area.center.x - 0.5f;
            for (int i = 1; i <= rows; i++) {
                float y = house.Area.yMin - DriveDistance - i * (CourtyardPlanner.DriveWidth - overlap);
                yield return new RoadLine { Points = new List<Vector2> { new(x - halfLength, y), new(x + halfLength, y) }, Width = CourtyardPlanner.DriveWidth, IsDrive = true, IsPocket = true, Name = house.StreetName };
            }
        }

        // Дети ходят к проезду напрямик: вверх, а от площадки сбоку от здания вбок
        private void AddTrailToDrive(PlacedHouse house, Vector2 from) {
            Vector2Int start = Vector2Int.FloorToInt(from), side = from.x < house.Area.center.x ? Vector2Int.right : Vector2Int.left;
            foreach (Vector2Int step in new[] { Vector2Int.up, side }) {
                Vector2Int cell = start;
                while (house.Grounds.Contains(cell) && !house.Area.Contains(cell) && !_plan.RoadCells.Contains(cell)) {
                    cell += step;
                }

                if (_plan.RoadCells.Contains(cell)) {
                    AddTrail(new List<Vector2> { from, step.x == 0 ? new Vector2(from.x, cell.y) : new Vector2(cell.x, from.y) });
                    return;
                }
            }
        }

        // Напрямик от площадки к улице перед школой
        private void AddGatePath(PlacedHouse house) {
            const int maxOutside = 40;
            int x = house.Position.x + house.Plan.Passages.First(p => p.IsEntrance).Area.xMin, y = house.Area.yMin - 1;
            while (_plan.RoadCells.Contains(new Vector2Int(x, y)) || y > house.Area.yMin - 12) {
                y--;
            }

            int start = y;
            while (y > house.Grounds.yMin - maxOutside && new RectInt(x - GateHalfWidth, y, 2 * GateHalfWidth + 1, 1).GetCells().All(_plan.IsOpen)) {
                y--;
            }

            if (y < house.Grounds.yMin && _plan.RoadCells.Contains(new Vector2Int(x, y - 1))) {
                _gates.Add(x);
                AddTrail(new List<Vector2> { new(x + 0.5f, start + 1f), new(x, (start + y) / 2f), new(x + 0.5f, y - 1f) });
            }
        }

        private void AddTrail(List<Vector2> points) {
            _plan.AddTrail(points, TrailLine.Wide, true);
            IEnumerable<Vector2Int> cells = Enumerable.Range(0, Mathf.CeilToInt(CityCurve.GetLength(points)) + 1).Select(i => Vector2Int.RoundToInt(CityCurve.GetPoint(points, i).point)).SelectMany(c => new RectInt(c - Vector2Int.one, Vector2Int.one * 3).GetCells());
            _plan.Paths.UnionWith(cells.Where(_plan.IsFree).ToList());
        }

        // Поле длинной стороной вглубь: ворота нарисованы только анфас
        private RoadLine AddField(PlacedHouse house) {
            const float trackWidth = 5f;
            foreach (Vector2Int size in Fields) {
                if (FindFree(house, size, true) is not { } field) {
                    continue;
                }

                _plan.Grounds.Add(field);
                int goalWidth = FurnitureShapes.Get(FurnitureType.GoalFar).Width, goalX = field.xMin + (field.width - goalWidth) / 2;
                int inset = Mathf.CeilToInt(trackWidth) + 3;
                Vector2Int far = new(goalX, field.yMax - inset - 3), near = new(goalX, field.yMin + inset);
                TryAdd(FurnitureType.GoalFar, far.x, far.y);
                TryAdd(FurnitureType.GoalNear, near.x, near.y);
                AddFieldMarking(_plan, new RectInt(field.xMin + inset, near.y, field.width - 2 * inset, far.y - near.y + 1), goalX, goalWidth);
                AddYard(house, field);
                AddTrailToDrive(house, new Vector2(field.center.x, field.yMax));
                return new RoadLine { Points = GetLoop(field, trackWidth / 2f + 1f), Width = trackWidth, IsYard = true, IsTrack = true };
            }

            AddYard(house, default);
            return null;
        }

        // Белые линии: края, середина и площадки у ворот
        public static void AddFieldMarking(DistrictPlan plan, RectInt field, int goalX, int goalWidth) {
            const float width = 0.25f;
            const int aside = 4, depth = 8;
            void AddFrame(RectInt area) {
                plan.Markings.Add(new Rect(area.xMin, area.yMin, area.width, width));
                plan.Markings.Add(new Rect(area.xMin, area.yMax - width, area.width, width));
                plan.Markings.Add(new Rect(area.xMin, area.yMin, width, area.height));
                plan.Markings.Add(new Rect(area.xMax - width, area.yMin, width, area.height));
            }

            AddFrame(field);
            plan.Markings.Add(new Rect(field.xMin, field.center.y - width / 2f, field.width, width));
            AddFrame(new RectInt(goalX - aside, field.yMin, goalWidth + 2 * aside, depth));
            AddFrame(new RectInt(goalX - aside, field.yMax - depth, goalWidth + 2 * aside, depth));
        }

        // Турники и скамейка сбоку от поля
        private void AddYard(PlacedHouse house, RectInt field) {
            Vector2Int size = new(16, 9);
            RectInt? place = Enumerable.Range(0, 20).Select(i => new RectInt(field.xMin - size.x - 3, field.yMax - 14 - i * 3, size.x, size.y)).Where(p => field.width > 0 && IsInside(house, p)).Cast<RectInt?>().FirstOrDefault() ?? FindFree(house, size, false);
            if (place is not { } yard) {
                return;
            }

            _plan.Grounds.Add(yard);
            TryAdd(FurnitureType.ChinUpBars, yard.xMin + 4, yard.yMin + 4);
            // Лицом к нам: сидящий видит площадку
            TryAdd(FurnitureType.Bench, yard.xMax - 4, yard.yMin + 6);
            new SurfacePicker(_random, _plan).AddSmall(new RectInt(yard.xMin + 1, yard.yMin + 1, yard.width - 1, yard.height - 1));
            AddTrailToDrive(house, new Vector2(yard.xMin + 2, yard.yMin + 4));
        }

        private static List<Vector2> GetLoop(RectInt area, float inset) {
            const float radius = 13f;
            const int parts = 7;
            Vector2 min = area.min + Vector2.one * (inset - 0.5f), max = area.max - Vector2.one * (inset + 0.5f);
            List<Vector2> points = new();
            for (int corner = 0; corner < 4; corner++) {
                Vector2 center = new(corner is 0 or 3 ? max.x - radius : min.x + radius, corner < 2 ? max.y - radius : min.y + radius);
                for (int i = 0; i <= parts; i++) {
                    float angle = Mathf.PI / 2f * (corner + (float)i / parts);
                    points.Add(center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius);
                }
            }

            points.Add(points[0]);
            return points;
        }

        // Навес в глубине площадки, перед ним песочница и горка, между группами кусты
        private void AddGroupGrounds(PlacedHouse house) {
            const int toyRow = 9, toBorder = 8;
            int withoutTyres = _random.Next(Groups);
            bool isFirstMirrored = _random.Chance(0.5f);
            for (int i = 0; i < Groups; i++) {
                if (FindFree(house, GroupGround, i % 2 == 0) is not { } ground) {
                    return;
                }

                _plan.Grounds.Add(ground);
                // У групп друг за другом проход между навесом и горкой на одной линии, у соседних площадки зеркальные
                bool isMirrored = isFirstMirrored == (i % 2 == 0);
                FurnitureShape pavilion = FurnitureShapes.Get(FurnitureType.ShadePavilion);
                int At(int x, FurnitureType type) => isMirrored ? ground.xMax - x - FurnitureShapes.Get(type).Width : ground.xMin + x;
                TryAdd(FurnitureType.ShadePavilion, At(2, FurnitureType.ShadePavilion), ground.yMax - pavilion.Depth - 4);
                // К площадке сбоку от здания дорожка идёт вдоль неё: горка стоит за дорожкой, а не на ней
                bool isBeside = house.Area.yMin - DriveDistance < ground.yMax;
                Vector2Int toy = new(At(17 + _random.Range(0, 1), Toys[i]), ground.yMax - (isBeside ? 6 : 9 + _random.Range(0, 2)));
                TryAdd(Toys[i], toy.x, toy.y, _random.Chance(0.5f));
                int toyWidth = FurnitureShapes.Get(Toys[i]).Width;
                RectInt surface = new(toy.x - 1, toy.y - 3, toyWidth + 2, 7);
                new SurfacePicker(_random, _plan).AddSmall(surface);

                // Воспитатель сидит лицом к песочнице, за ней сбоку: с той или с другой стороны
                int sandboxY = ground.yMax - pavilion.Depth - toyRow - 3 - _random.Range(0, 2);
                bool isBenchOutside = i % 3 == 0;
                TryAdd(FurnitureType.Sandbox, At(isBenchOutside ? 7 : _random.Range(2, 3), FurnitureType.Sandbox), sandboxY);
                TryAdd(FurnitureType.Bench, At(isBenchOutside ? 3 : 9, FurnitureType.Bench), sandboxY + 3 + _random.Range(0, 1));
                if (i != withoutTyres) {
                    TryAdd(FurnitureType.Tyres, At(_random.Range(18, 20), FurnitureType.Tyres), ground.yMin + _random.Range(2, 7), _random.Chance(0.5f));
                }

                // Дорожка начинается под покрытием и выходит из-под бортика. Вход у каждой группы чуть сбоку от середины
                AddTrailToDrive(house, new Vector2(surface.xMin + surface.width / 2 + _random.Range(-1, 1), surface.yMax - 3));
                foreach (int x in new[] { ground.xMin - 1, ground.xMax - 2 }) {
                    // У ограды своя изгородь
                    if (x - house.Grounds.xMin < toBorder || house.Grounds.xMax - x < toBorder) {
                        continue;
                    }

                    _plan.AddHedge(x, YardPlanner.GetHedge(_random, ground.yMin + 1, ground.yMax - 1), HedgeGap);
                }
            }
        }

        // Ближе к зданию и к нужному краю участка
        private RectInt? FindFree(PlacedHouse house, Vector2Int size, bool isOnRight) {
            const int step = 2;
            RectInt plot = house.Grounds;
            for (int y = house.Area.yMin - FieldGap - size.y; y >= plot.yMin + FieldGap; y -= step) {
                for (int i = FieldGap + 1; i + size.x + FieldGap <= plot.width; i += step) {
                    RectInt place = new(isOnRight ? plot.xMax - i - size.x : plot.xMin + i, y, size.x, size.y);
                    if (IsInside(house, place)) {
                        return place;
                    }
                }
            }

            return null;
        }

        private bool IsInside(PlacedHouse house, RectInt place) {
            RectInt plot = house.Grounds, wide = new(place.position - Vector2Int.one * GroupGap, place.size + Vector2Int.one * (2 * GroupGap));
            return place.xMin > plot.xMin && place.xMax < plot.xMax && place.yMin > plot.yMin && place.yMax < plot.yMax && !_plan.Grounds.Any(wide.Overlaps) && _plan.IsFree(place);
        }

        private void TryAdd(FurnitureType type, int x, int y, bool isMirrored = false) {
            FurniturePlan item = new() { Type = type, Position = new Vector2Int(x, y), IsMirrored = isMirrored };
            if (_plan.IsFree(item.Footprint)) {
                _plan.AddObject(item);
            }
        }
    }
}
