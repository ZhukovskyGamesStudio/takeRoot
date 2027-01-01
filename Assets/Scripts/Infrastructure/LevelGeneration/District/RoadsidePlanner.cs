using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    // Остановки у бордюра, ларьки за тротуаром, знаки у переходов и шлагбаумы. Ставятся до участков: заборы их обходят
    public class RoadsidePlanner {
        // Наклонная улица ушла бы от прямого павильона
        private const float MaxSlant = 0.3f;
        private const int MaxShift = 60, Step = 2;

        private const int KioskColors = 100, BinViews = 2;

        // Остановка напротив не ровно через дорогу, а чуть дальше по ходу
        private const float OppositeShift = 26f;

        // На самом перекрёстке не останавливаются
        private const float CrossingDistance = 14f;

        private readonly Random _random;
        private readonly DistrictPlan _plan;

        public RoadsidePlanner(Random random, DistrictPlan plan) {
            _random = random;
            _plan = plan;
        }

        // Автобус ходит в обе стороны, поэтому павильонов два
        public void AddBusStop(Vector2 place) {
            if (FindStreet(place) is not { } street) {
                return;
            }

            // Плитка от бордюра до тротуара лежит вместе с остановкой
            float? here = TryAddAlong(street.road, street.along, 1, GetStop, TryPlaceAtKerb), opposite = TryAddAlong(street.road, street.along + OppositeShift, -1, GetStop, TryPlaceAtKerb);
            if (here is { } from && opposite is { } to) {
                new ZebraPlanner(_plan).AddBetween(street.road, from, to);
            }
        }

        // Ларёк бывает только у тротуара: посреди травы к нему никто не подойдёт
        public void AddKiosk(Vector2 place) {
            // Два одинаковых рядом не ставят: новый стоит через один
            const float near = 60f;
            FurniturePlan GetKiosk(Side side) => side == Side.South ? null : new FurniturePlan { Type = FurnitureType.Kiosk, View = _random.Next(KioskColors) };
            if (FindStreet(place) is not { } street) {
                return;
            }

            int side = _random.Chance(0.5f) ? 1 : -1;
            if (TryAddAlong(street.road, street.along, side, GetKiosk, TryPlace) == null && TryAddAlong(street.road, street.along, -side, GetKiosk, TryPlace) == null) {
                return;
            }

            FurniturePlan kiosk = _plan.Pavilions[^1];
            FurniturePlan neighbour = _plan.Pavilions.Where(p => p != kiosk && p.Type is FurnitureType.Kiosk or FurnitureType.KioskModern && (p.Position - kiosk.Position).magnitude < near).OrderBy(p => (p.Position - kiosk.Position).sqrMagnitude).FirstOrDefault();
            if (neighbour == null ? _random.Chance(0.5f) : neighbour.Type == FurnitureType.Kiosk) {
                kiosk.Type = FurnitureType.KioskModern;
            }

            PaveKiosk(kiosk, street.road);
        }

        // side — с какой стороны от улицы стоит павильон: открыт он всегда к ней
        private static FurniturePlan GetStop(Side side) => side switch {
            Side.North => new FurniturePlan { Type = FurnitureType.BusStopGlass },
            Side.South => new FurniturePlan { Type = FurnitureType.BusStopGlassBack },
            _ => new FurniturePlan { Type = FurnitureType.BusStopGlassSide, IsMirrored = side == Side.East }
        };

        // Перед окошком плитка до самого тротуара
        private void PaveKiosk(FurniturePlan kiosk, RoadLine road) {
            const int depth = 3, reach = 12;
            RectInt area = kiosk.Footprint;
            Vector2 center = area.center, street = CityCurve.GetPoint(road.Points, CityCurve.GetNearest(road.Points, center).along).point;
            int left = area.xMin, right = area.xMax - 1;
            if (Mathf.Abs(street.x - center.x) > Mathf.Abs(street.y - center.y)) {
                int step = street.x < center.x ? -1 : 1, edge = step < 0 ? left : right;
                for (int i = 0; i < reach && CityCurve.GetNearest(road.Points, new Vector2(edge, area.yMin - 1)).distance > road.Reach - 1f; i++) {
                    edge += step;
                }

                (left, right) = (Mathf.Min(left, edge), Mathf.Max(right, edge));
            }

            // Дальний от улицы край шире: там урна
            const int forBin = 2;
            bool isBinRight = street.x < center.x;
            (left, right) = isBinRight ? (left, right + forBin) : (left - forBin, right);
            RectInt front = new(left, area.yMin - depth, right - left + 1, depth);
            if (front.GetCells().All(c => _plan.Area.Contains(c) && _plan.IsWalkable(c))) {
                _plan.Pave(new Vector2(left + 0.5f, area.yMin - depth / 2f), new Vector2(right - 0.5f, area.yMin - depth / 2f), Vector2.up, depth / 2f);
                TryAddBin(new Vector2Int(isBinRight ? area.xMax : area.xMin - 1, area.yMin - 1));
            }
        }

        private void TryAddBin(Vector2Int cell) {
            if (_plan.Area.Contains(cell) && _plan.IsWalkable(cell)) {
                _plan.AddObject(new FurniturePlan { Type = FurnitureType.StreetBin, Position = cell, View = _random.Next(BinViews) });
            }
        }

        // Знак виден только едущим вверх или вниз по экрану: ребром он не нарисован. Стоит справа по ходу, перед переходом
        public void AddSigns() {
            const int crossing = 0, back = 5, toLight = 7;
            const float maxSlant = 0.25f, toKerb = 1.6f, gap = 1.5f, minLawn = 3f;
            foreach ((RoadLine road, List<float> places) in _plan.Zebras) {
                foreach (float along in places) {
                    (Vector2 point, Vector2 direction) = CityCurve.GetPoint(road.Points, along);
                    if (road.Lawn < minLawn || Mathf.Abs(direction.x) > maxSlant) {
                        continue;
                    }

                    Vector2 up = direction.y > 0f ? direction : -direction, right = new(up.y, -up.x);
                    foreach (int side in new[] { 1, -1 }) {
                        Vector2 pole = point + side * (right * (road.Width / 2f + toKerb) - up * (ZebraPlanner.Width / 2f + gap));
                        // Столб посередине двух клеток
                        FurniturePlan sign = new() { Type = FurnitureType.StreetSign, Position = new Vector2Int(Mathf.RoundToInt(pole.x - 0.5f), Mathf.RoundToInt(pole.y)), View = side > 0 ? crossing : back };
                        if (IsOnLawn(sign, road) && !_plan.Objects.Any(o => o.Type == FurnitureType.TrafficLight && (o.Position - sign.Position).sqrMagnitude < toLight * toLight)) {
                            _plan.AddObject(sign);
                        }
                    }
                }
            }
        }

        // Урны за тротуаром через равный шаг, по очереди с двух сторон. Над тротуаром рядом лавочка: спинкой к дороге она не нарисована
        public void AddPavementBins() {
            const float step = 46f, gap = 1f, slant = 0.1f, toHouse = 44f;
            const int benchGap = 2, apart = 8;
            foreach (RoadLine road in _plan.Roads.Where(r => r.HasSidewalks).ToList()) {
                float length = CityCurve.GetLength(road.Points);
                int side = 1;
                for (float along = step / 2f; along < length; along += step) {
                    TryAddBeside(road, along, side);
                    side = -side;
                }
            }

            void TryAddBeside(RoadLine road, float along, int side) {
                for (float shift = 0f; shift < step / 2f; shift += 2f) {
                    (Vector2 point, Vector2 direction) = CityCurve.GetPoint(road.Points, along + shift);
                    Vector2 away = Vector2.Perpendicular(direction) * side;
                    Vector2Int cell = Vector2Int.RoundToInt(point + away * (road.Reach + gap));
                    PlacedHouse nearest = _plan.Houses.Where(h => !h.Plan.IsUtility).OrderBy(h => GetDistance(h.Area, cell)).FirstOrDefault();
                    if (nearest == null || nearest.Plan.IsPrivate || GetDistance(nearest.Area, cell) > toHouse || !IsClear(new RectInt(cell, Vector2Int.one)) || _plan.Objects.Any(o => o.Type == FurnitureType.StreetBin && (o.Position - cell).sqrMagnitude < apart * apart)) {
                        continue;
                    }

                    TryAddBin(cell);
                    FurniturePlan bench = new() { Type = FurnitureType.Bench, Position = cell + Vector2Int.right * benchGap };
                    if (away.y > 0f && Mathf.Abs(away.x) < slant && IsClear(bench.Footprint)) {
                        _plan.AddObject(bench);
                    }

                    return;
                }
            }

            bool IsClear(RectInt area) => _plan.IsFree(area) && !_plan.IsNearTrail(area, 0) && !_plan.Lots.Any(l => l.Overlaps(area)) && !_plan.Houses.Any(h => h.Drawn.Overlaps(area));

            static float GetDistance(RectInt area, Vector2Int cell) => new Vector2(Mathf.Max(area.xMin - cell.x, cell.x - area.xMax, 0), Mathf.Max(area.yMin - cell.y, cell.y - area.yMax, 0)).magnitude;
        }

        // Тумба слева от въезда во двор, стрела поперёк. Занята только клетка под тумбой, пройти можно и под стрелой
        public void AddBarriers() {
            const int most = 2, arm = 9;
            const float chance = 0.6f, fromStreet = 5f, reach = 40f, straight = 0.02f, toKerb = 0.7f;
            int added = 0;
            foreach (RoadLine drive in _plan.Roads.Where(r => r.IsDrive && !r.IsPocket).OrderBy(_ => _random.Next()).ToList()) {
                if (added >= most || !_random.Chance(chance)) {
                    continue;
                }

                // Въезд там, где проезд начинается от улицы: в тупике шлагбаума не бывает
                float length = CityCurve.GetLength(drive.Points);
                bool isOpen = _random.Chance(0.4f);
                List<List<float>> mouths = new();
                foreach (bool isEnd in new[] { false, true }) {
                    Vector2 mouth = isEnd ? drive.Points[^1] : drive.Points[0];
                    RoadLine street = _plan.Roads.Find(r => r.HasSidewalks && CityCurve.GetNearest(r.Points, mouth).distance < r.Width / 2f);
                    if (street != null) {
                        mouths.Add(Enumerable.Range(0, Mathf.FloorToInt(Mathf.Min(reach, length))).Select(i => isEnd ? length - i : i).Select(i => (float)i).Where(i => CityCurve.GetNearest(street.Points, CityCurve.GetPoint(drive.Points, i).point).distance > street.Reach + fromStreet).ToList());
                    }
                }

                // Со второго въезда двор тоже закрыт, иначе в шлагбауме нет смысла
                List<FurniturePlan> barriers = mouths.Select(FindBarrier).ToList();
                bool isApart = barriers.Count < 2 || barriers.All(b => b != null) && (barriers[0].Position - barriers[1].Position).magnitude > 2 * arm;
                if (barriers.Count > 0 && barriers.All(b => b != null) && isApart && added + barriers.Count <= most) {
                    barriers.ForEach(_plan.AddObject);
                    added += barriers.Count;
                }

                FurniturePlan FindBarrier(List<float> places) => places.Select(FindBarrierAt).FirstOrDefault(b => b != null);

                FurniturePlan FindBarrierAt(float along) {
                    (Vector2 point, Vector2 direction) = CityCurve.GetPoint(drive.Points, along);
                    if (Mathf.Abs(direction.x) > straight || _plan.Roads.Any(r => r != drive && !r.HasSidewalks && CityCurve.GetNearest(r.Points, point).distance < r.Reach + drive.Reach + 1f)) {
                        return null;
                    }

                    bool isMirrored = _random.Chance(0.5f);
                    return Create(isMirrored) ?? Create(!isMirrored);

                    FurniturePlan Create(bool isFromRight) {
                        float side = isFromRight ? 1f : -1f;
                        Vector2Int cell = new(Mathf.RoundToInt(point.x + side * (drive.Width / 2f + toKerb)), Mathf.RoundToInt(point.y));
                        RectInt under = new(isFromRight ? cell.x - arm : cell.x + 1, cell.y - 1, arm, 3), around = new(cell.x - 1, cell.y - 1, 3, 3);
                        if (!around.GetCells().Concat(under.GetCells()).All(c => _plan.Area.Contains(c) && _plan.IsWalkable(c)) || _plan.IsNearTrail(new RectInt(cell, Vector2Int.one), 1)) {
                            return null;
                        }

                        return new FurniturePlan { Type = isOpen ? FurnitureType.BarrierOpen : FurnitureType.BarrierClosed, Position = cell, IsMirrored = isFromRight };
                    }
                }
            }
        }

        // На полосе между бордюром и тротуаром, не на дорожке и не у чужого проезда
        private bool IsOnLawn(FurniturePlan item, RoadLine road) {
            RectInt area = item.Footprint;
            return area.GetCells().All(c => _plan.Area.Contains(c) && _plan.IsWalkable(c)) && item.Drawn.yMax <= _plan.Area.yMax && !_plan.Lots.Any(l => l.Overlaps(area)) && !_plan.IsNearTrail(area, 0) &&
                   !_plan.Roads.Any(r => r != road && CityCurve.GetNearest(r.Points, area.center).distance < r.Reach + area.width / 2f) && !_plan.Houses.Any(h => h.Drawn.Overlaps(area)) && !_plan.IsTouchingPavilion(item.Drawn);
        }

        private (RoadLine road, float along)? FindStreet(Vector2 place) {
            return _plan.Roads.Where(r => r.HasMarking).Select(r => (road: r, nearest: CityCurve.GetNearest(r.Points, place))).OrderBy(r => r.nearest.distance)
                .Select(r => ((RoadLine, float)?)(r.road, r.nearest.along)).FirstOrDefault();
        }

        // null — места не нашлось
        private float? TryAddAlong(RoadLine road, float along, int side, System.Func<Side, FurniturePlan> create, System.Func<FurniturePlan, Vector2, Side, RoadLine, bool> place) {
            float length = CityCurve.GetLength(road.Points);
            for (int shift = 0; shift <= MaxShift; shift += Step) {
                foreach (float at in new[] { along + shift, along - shift }) {
                    if (at < 0f || at > length) {
                        continue;
                    }

                    (Vector2 point, Vector2 direction) = CityCurve.GetPoint(road.Points, at);
                    Vector2 normal = Vector2.Perpendicular(direction) * side;
                    bool isAcross = Mathf.Abs(normal.y) > Mathf.Abs(normal.x);
                    if (Mathf.Min(Mathf.Abs(normal.x), Mathf.Abs(normal.y)) > MaxSlant || IsNearCrossing(road, point)) {
                        continue;
                    }

                    Side aside = isAcross ? normal.y > 0f ? Side.North : Side.South : normal.x > 0f ? Side.East : Side.West;
                    FurniturePlan item = create(aside);
                    if (item != null && place(item, point, aside, road)) {
                        Add(item);
                        return at;
                    }
                }
            }

            return null;
        }

        // Между бордюром и тротуаром: автобус открывает двери прямо к ней. Под ней и вокруг плитка от бордюра до тротуара
        private bool TryPlaceAtKerb(FurniturePlan item, Vector2 point, Side side, RoadLine road) {
            const float gapAcross = 0.8f, gapBeside = 1.8f, under = 1f;
            const int binGap = 2;
            const float toCorner = 6f;
            Vector2 away = side switch { Side.North => Vector2.up, Side.South => Vector2.down, Side.East => Vector2.right, _ => Vector2.left };
            bool isAcross = away.y != 0f;
            Vector2Int size = item.Footprint.size;
            Vector2 direction = CityCurve.GetPoint(road.Points, CityCurve.GetNearest(road.Points, point).along).direction;
            // У наклонной улицы бордюр ближе к одному из углов
            float slant = Mathf.Min(Mathf.Abs(direction.x), Mathf.Abs(direction.y)) * (isAcross ? size.x : size.y) / 2f;
            float depth = isAcross ? size.y : size.x, gap = (isAcross ? gapAcross : gapBeside) + slant;
            if (road.Lawn < depth + gap) {
                return false;
            }

            // Автобус у остановки не перекрывает въезд во двор
            if (_plan.Roads.Any(r => r != road && !r.IsPocket && CityCurve.GetNearest(r.Points, point).distance < r.Reach + (isAcross ? size.x : size.y) / 2f + toCorner)) {
                return false;
            }

            // Клетка рисуется вокруг своей целой точки
            item.Position = Vector2Int.RoundToInt(point + away * (road.Width / 2f + gap + depth / 2f) - (Vector2)size / 2f + Vector2.one / 2f);
            RectInt area = item.Footprint;
            RectInt wide = isAcross ? new RectInt(area.xMin - binGap - 1, area.yMin, area.width + 2 * binGap + 2, area.height) : new RectInt(area.xMin, area.yMin - binGap - 1, area.width, area.height + 2 * binGap + 2);
            if (!wide.GetCells().All(c => _plan.Area.Contains(c) && _plan.IsWalkable(c)) || !IsOnLawn(item, road) || _plan.IsNearTrail(wide, 1)) {
                return false;
            }

            Vector2 along = isAcross ? Vector2.right : Vector2.up, middle = area.center - Vector2.one / 2f;
            float half = (isAcross ? size.x : size.y) / 2f + binGap + 0.5f;
            Vector2 kerb = middle + away * (road.Width / 2f - under - Mathf.Abs(Vector2.Dot(middle - point, away)));
            _plan.Pave(kerb, kerb + away * (under + road.Lawn + road.Sidewalk / 2f), along, half);
            // Урна со стороны, где нет таблички
            TryAddBin(isAcross ? new Vector2Int(area.xMin - binGap, area.yMin + 1) : new Vector2Int(item.IsMirrored ? area.xMax - 1 : area.xMin, area.yMin - binGap));
            return true;
        }

        // Отъезжает от середины улицы, пока не окажется за тротуаром
        private bool TryPlace(FurniturePlan item, Vector2 point, Side side, RoadLine road) {
            Vector2Int away = side switch { Side.North => Vector2Int.up, Side.South => Vector2Int.down, Side.East => Vector2Int.right, _ => Vector2Int.left };
            Vector2Int size = item.Footprint.size;
            Vector2 corner = point - (Vector2)size / 2f + (Vector2)away * (away.y == 0 ? size.x : size.y) / 2f;
            const int slack = 3;
            for (int i = Mathf.FloorToInt(road.Reach); i <= road.Reach + slack; i++) {
                item.Position = Vector2Int.RoundToInt(corner + (Vector2)away * i);
                if (IsFree(item)) {
                    // Клетки дороги взяты с запасом: вплотную к тротуару на одну ближе
                    item.Position -= away;
                    return true;
                }
            }

            return false;
        }

        private bool IsNearCrossing(RoadLine road, Vector2 point) => _plan.Roads.Any(r => r != road && r.HasSidewalks && CityCurve.GetNearest(r.Points, point).distance < r.Reach + CrossingDistance);

        // Крыша дома, нарисованная за ним, закрыла бы павильон, и сам он не закрывает соседний
        private bool IsFree(FurniturePlan item) {
            RectInt area = item.Footprint, drawn = item.Drawn;
            return drawn.yMax <= _plan.Area.yMax && _plan.IsFree(area) && !_plan.Houses.Any(h => h.Drawn.Overlaps(area)) && !_plan.IsTouchingPavilion(drawn) && !_plan.Objects.Any(o => CityCars.IsCar(o.Type) && o.Drawn.Overlaps(drawn));
        }

        private void Add(FurniturePlan item) {
            _plan.AddObject(item);
            _plan.Pavilions.Add(item);
        }
    }
}
