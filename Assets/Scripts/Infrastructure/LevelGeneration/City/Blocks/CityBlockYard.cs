using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    // Двор между домами: проезд кольцом мимо подъездов, выезды на улицы, карманы для машин и пешеходная середина
    public class CityBlockYard {
        // От стены до середины проезда: клумба, тротуар и половина дороги
        private const int ToDrive = 7, HalfDrive = 3;
        private const int ClosedGap = 13, ToStreet = 19, MinWidth = 5, MinYard = 250;
        private const int PocketDepth = 5;
        private static readonly Vector2Int KindergartenPlot = new(72, 60);

        private readonly Random _random;
        private readonly CityPlan _plan;
        private readonly CityBlock _block;
        private readonly BlockField _land;
        private readonly CityBlockHouses _houses;
        private readonly List<(Vector2 from, Vector2 to, Side side)> _exits = new();
        private BlockField _yard;
        private CityBuilding _lockedMall;
        private List<Vector2> _ring;

        public CityBlockYard(Random random, CityPlan plan, CityBlock block, BlockField land, CityBlockHouses houses) {
            _random = random;
            _plan = plan;
            _block = block;
            _land = land;
            _houses = houses;
        }

        public void Plan(bool needsKindergarten) {
            _yard = FindYard();
            _ring = _yard?.Trace(3f);
            if (_ring == null) {
                _block.Yard = YardKind.Small;
                AddThroughDrives();
                ServeHouses();
                LinkLots();
                AddGates();
                AddStreetBays();
                return;
            }

            _ring.Add(_ring[0]);
            _block.Drives.Add(new CityDrive { Points = _ring });
            AddExits();
            ServeHouses();
            LinkLots();
            FillCore(needsKindergarten);
            AddGates();
            AddPockets();
            AddStreetBays();
            AddFootways();
        }

        // Дом в стороне от кольца: свой проезд вдоль стены до ближайшей дороги с обеих сторон
        private void ServeHouses() {
            const float maxAway = 12f, beyond = 6f;
            foreach (CityBuilding house in _block.Buildings.Where(b => b.EntranceCount > 0)) {
                List<List<Vector2>> roads = _block.Drives.Concat(_block.Exits).Select(d => d.Points).ToList();
                if (GetEntrances(house).All(e => roads.Any(r => CityCurve.GetNearest(r, e.point).distance < maxAway))) {
                    continue;
                }

                Vector2 normal = BlockEdge.GetNormal(house.Entrances.Value), along = new(Mathf.Abs(normal.y), Mathf.Abs(normal.x));
                float half = Vector2.Dot(along, house.Area.size) / 2f;
                Vector2 wall = house.Area.center + Vector2.Scale(normal, house.Area.size) / 2f;
                // Чуть дальше от своей стены, если тогда проезд достанется и дому напротив
                Vector2[] others = _block.Buildings.Where(b => b.EntranceCount > 0 && b != house).SelectMany(GetEntrances).Select(e => e.point).Where(e => roads.All(r => CityCurve.GetNearest(r, e).distance > maxAway)).ToArray();
                Vector2 middle = Enumerable.Range(ToDrive, (int)maxAway - ToDrive).Select(d => wall + normal * d).OrderByDescending(m => others.Count(o => Mathf.Abs(Vector2.Dot(o - m, normal)) < maxAway && Mathf.Abs(Vector2.Dot(o - m, along)) < half + maxAway)).First();
                Vector2? back = FindRoad(middle, -along, roads, half), ahead = FindRoad(middle, along, roads, half);
                if (back.HasValue || ahead.HasValue) {
                    float end = half - beyond;
                    _block.Drives.Add(new CityDrive { Points = new List<Vector2> { back ?? middle - along * end, ahead ?? middle + along * end } });
                }
            }
        }

        // До проезда двора, а если он не на пути, то до улицы
        private Vector2? FindRoad(Vector2 from, Vector2 way, List<List<Vector2>> roads, float atLeast) {
            const float maxLength = 90f;
            Vector2? street = FindStreet(from, way, HalfDrive, maxLength + atLeast);
            for (float along = atLeast * 0.7f; along < maxLength; along += 0.5f) {
                Vector2 point = from + way * along;
                RectInt slot = new(Vector2Int.FloorToInt(point - Vector2.one * HalfDrive), Vector2Int.one * (2 * HalfDrive));
                if (!_land.Has(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y)) || _houses.Solid.Any(s => s.Overlaps(slot))) {
                    break;
                }

                if (roads.Any(r => CityCurve.IsNear(r, point, 0.6f))) {
                    return point;
                }
            }

            return street;
        }

        // Перед магазинами у самой улицы стоят машины покупателей, если тротуар там широкий
        private void AddStreetBays() {
            const int inset = 6, minStrip = 12, fromStreet = 30;
            foreach (CityBuilding house in _block.Buildings.Where(b => b.HasShop && b.Shops is (Side.North or Side.South))) {
                BlockEdge edge = new(_land, house.Shops.Value);
                RectInt area = house.Area;
                if (edge.Place(area.xMin + inset, area.width - 2 * inset, PocketDepth, 0, 3) is not { } bay || Mathf.Abs(bay.center.y - area.center.y) is var distance && (distance < area.height / 2f + minStrip || distance > fromStreet + area.height)) {
                    continue;
                }

                List<CityDrive> crossing = _block.Drives.Concat(_block.Exits).ToList();
                if (!crossing.Concat(_block.LotExits).Any(d => CityCurve.IsNear(d.Points, bay.center, bay.width / 2f + HalfDrive))) {
                    _block.Pockets.Add(bay);
                }
            }
        }

        public CityBuilding FindUnreachable() {
            const float maxAway = 12f;
            List<List<Vector2>> roads = _block.Drives.Concat(_block.Exits).Select(d => d.Points).ToList();
            return _lockedMall ?? _block.Buildings.Where(b => b.EntranceCount > 0).FirstOrDefault(b => GetEntrances(b).Any(e => roads.All(r => CityCurve.GetNearest(r, e.point).distance > maxAway)));
        }

        // Сколько раз дороги двора выходят на улицу. Въезды на стоянку торгового центра не в счёт
        public int CountExits() {
            const float atStreet = 2f;
            return _block.Drives.Concat(_block.Exits).SelectMany(d => new[] { d.Points[0], d.Points[^1] }).Count(e => _block.Streets.Any(s => CityCurve.IsNear(s.Points, e, atStreet)));
        }

        // Двор раскладывают заново: дома остаются
        public void Clear() {
            bool IsYard(CityBuilding building) => building.Kind is BuildingKind.Kindergarten or BuildingKind.CultureHouse;
            _plan.Buildings.RemoveAll(b => IsYard(b) && _block.Buildings.Contains(b));
            _block.Buildings.RemoveAll(IsYard);
            _block.Drives.Clear();
            _block.Exits.Clear();
            _block.LotExits.Clear();
            _block.Pockets.Clear();
            _block.Parts.Clear();
            _block.Footways.Clear();
            _block.Core = null;
        }

        // Всё, что обведено домами и не ближе к ним, чем проезд. Просветы между домами двором не считаются
        private BlockField FindYard() {
            BlockField solid = _land.Invert();
            foreach (RectInt area in _houses.Solid.Concat(_houses.Fronts)) {
                solid.Fill(area);
            }

            BlockField free = solid.Dilate(ClosedGap).Erode(ClosedGap).Dilate(ToDrive - 1).Invert(), inner = _land.Erode(ToStreet);
            free = free.Select(i => free.Cells[i] && inner.Cells[i]);
            return free.Erode(MinWidth).Dilate(MinWidth).FindParts(MinYard).OrderByDescending(CountPorches).ThenByDescending(p => p.Count()).FirstOrDefault();
        }

        private int CountPorches(BlockField part) {
            const int reach = ToDrive + 2;
            return _block.Buildings.Where(b => b.EntranceCount > 0).SelectMany(GetEntrances).Count(e => part.Has(Mathf.FloorToInt(e.point.x + e.normal.x * reach), Mathf.FloorToInt(e.point.y + e.normal.y * reach)));
        }

        public static IEnumerable<(Vector2 point, Vector2 normal)> GetEntrances(CityBuilding house) {
            Vector2 normal = BlockEdge.GetNormal(house.Entrances.Value), along = new(Mathf.Abs(normal.y), Mathf.Abs(normal.x));
            Vector2 wall = house.Area.center + Vector2.Scale(normal, house.Area.size) / 2f;
            float length = Vector2.Dot(along, house.Area.size) / house.EntranceCount;
            return Enumerable.Range(0, house.EntranceCount).Select(i => (wall + along * (length * (i + 0.5f - house.EntranceCount / 2f)), normal));
        }

        // Двор уже, чем для кольца: один проезд насквозь, от улицы до улицы
        private void AddThroughDrives() {
            List<(Vector2 point, Vector2 normal)> entrances = _block.Buildings.Where(b => b.EntranceCount > 0).SelectMany(GetEntrances).ToList();
            HashSet<int> served = new();
            for (int i = 0; i < 3 && served.Count < entrances.Count; i++) {
                (List<Vector2> points, List<int> near, float score) best = default;
                RectInt bounds = _land.Bounds;
                foreach (bool isAlongX in new[] { true, false }) {
                    for (int at = (isAlongX ? bounds.yMin : bounds.xMin) + ToDrive; at < (isAlongX ? bounds.yMax : bounds.xMax) - ToDrive; at++) {
                        int middle = isAlongX ? (bounds.xMin + bounds.xMax) / 2 : (bounds.yMin + bounds.yMax) / 2;
                        Vector2 start = isAlongX ? new Vector2(middle, at) : new Vector2(at, middle), way = isAlongX ? Vector2.right : Vector2.up;
                        if (!_land.Has((int)start.x, (int)start.y) || FindStreet(start, -way, HalfDrive + 1, 300f) is not { } from || FindStreet(start, way, HalfDrive + 1, 300f) is not { } to) {
                            continue;
                        }

                        List<Vector2> points = new() { from, to };
                        List<int> near = Enumerable.Range(0, entrances.Count).Where(e => !served.Contains(e) && CityCurve.GetNearest(points, entrances[e].point).distance is > ToDrive - 2 and < 12f).ToList();
                        float score = near.Count * 100f - Vector2.Distance(from, to);
                        if (near.Count > 0 && (best.points == null || score > best.score)) {
                            best = (points, near, score);
                        }
                    }
                }

                if (best.points == null) {
                    return;
                }

                served.UnionWith(best.near);
                _block.Drives.Add(new CityDrive { Points = best.points });
            }
        }

        // Прямо по way до оси улицы. null — мешает дом или улицы там нет
        private Vector2? FindStreet(Vector2 from, Vector2 way, int half, float maxLength) {
            const float maxAhead = 24f;
            Vector2 side = Vector2.Perpendicular(way);
            bool isOut = false;
            float left = 0f;
            for (float along = 0f; along < maxLength; along++) {
                Vector2 point = from + way * along;
                if (!isOut) {
                    RectInt slot = new(Vector2Int.FloorToInt(point - Vector2.one * half), Vector2Int.one * (2 * half));
                    if (_houses.Solid.Any(s => s.Overlaps(slot))) {
                        return null;
                    }

                    isOut = !_land.Has(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
                    left = along;
                    if (isOut && !_plan.Ground.Has(point + way, GroundFlags.Street)) {
                        return null;
                    }
                }

                if (isOut && (along - left > maxAhead || _plan.Ground.Has(point, GroundFlags.Water | GroundFlags.Track))) {
                    return null;
                }

                if (isOut && _block.Streets.Any(s => CityCurve.IsNear(s.Points, point, 0.8f))) {
                    return point;
                }
            }

            return null;
        }

        private IEnumerable<(Vector2 from, Vector2 to, Side side)> FindWays(int half, float maxLength) {
            const float step = 3f, inside = 6f;
            CityWalk walk = new(_ring);
            for (float along = 0f; along < walk.Length; along += step) {
                Vector2 point = walk.GetPoint(along).point;
                foreach (Side side in new[] { Side.North, Side.South, Side.West, Side.East }) {
                    Vector2 normal = BlockEdge.GetNormal(side), inner = point - normal * inside, outer = point + normal * (MinWidth + 1);
                    if (_yard.Has(Mathf.FloorToInt(inner.x), Mathf.FloorToInt(inner.y)) && !_yard.Has(Mathf.FloorToInt(outer.x), Mathf.FloorToInt(outer.y)) && FindStreet(point, normal, half, maxLength) is { } street) {
                        yield return (point, street, side);
                    }
                }
            }
        }

        private void AddExits() {
            const float maxLength = 110f, perimeterPerExit = 210f, apart = 45f, junction = 26f, atJunction = 18f;
            List<Vector2> ends = _block.Streets.SelectMany(s => new[] { s.Points[0], s.Points[^1] }).ToList();
            List<(Vector2 from, Vector2 to, Side side)> ways = FindWays(HalfDrive + 1, maxLength).Where(w => ends.All(e => Vector2.Distance(e, w.to) > atJunction)).ToList();
            int count = Mathf.Clamp(Mathf.RoundToInt(CityCurve.GetLength(_ring) / perimeterPerExit), 2, 4);
            for (int i = 0; i < count; i++) {
                List<((Vector2 from, Vector2 to, Side side) way, float score)> scored = ways.Where(w => _exits.All(e => Vector2.Distance(e.to, w.to) > (i < 2 ? apart / 3f : apart))).Select(w => (w, GetScore(w))).ToList();
                if (scored.Count == 0) {
                    return;
                }

                (Vector2 from, Vector2 to, Side side) best = scored.OrderBy(s => s.score).First().way;
                _exits.Add(best);
                _block.Exits.Add(new CityDrive { Points = new List<Vector2> { best.from, best.to } });
            }

            float GetScore((Vector2 from, Vector2 to, Side side) way) {
                float score = Vector2.Distance(way.from, way.to) + (ends.Any(e => Vector2.Distance(e, way.to) < junction) ? 60f : 0f) + (_exits.Any(e => e.side == way.side) ? 70f : 0f);
                score -= _exits.Count == 0 ? 0f : Mathf.Min(120f, _exits.Min(e => Vector2.Distance(e.from, way.from))) * 0.5f;
                return score + (_houses.Covered.Any(c => c.Contains(Vector2Int.FloorToInt(Vector2.Lerp(way.from, way.to, 0.4f)))) ? 25f : 0f) + (GetStreet(way.to)?.Kind == StreetKind.Main ? 30f : 0f);
            }
        }

        private CityStreet GetStreet(Vector2 point) => _block.Streets.OrderBy(s => CityCurve.GetNearest(s.Points, point).distance).FirstOrDefault();

        // К школе и саду подъезжает машина с продуктами: проезд идёт вдоль входа, по возможности насквозь
        private void AddGates() {
            const float maxLength = 60f, maxSecond = 30f, toLane = PublicGroundPlanner.DriveDistance / (float)CityCells.TilesPerMeter;
            List<List<Vector2>> roads = _block.Drives.Concat(_block.Exits).Select(d => d.Points).Concat(_block.Streets.Select(s => s.Points)).ToList();
            foreach (CityBuilding building in _block.Buildings.Where(b => b.Plot.width > 0)) {
                float y = building.Area.yMin - toLane;
                Vector2 west = new(building.Area.xMin, y), east = new(building.Area.xMax, y);
                Vector2? back = FindGateRoad(building, west, Vector2.left, roads, maxLength), ahead = FindGateRoad(building, east, Vector2.right, roads, maxLength);
                if (back.HasValue && ahead.HasValue && Mathf.Max(west.x - back.Value.x, ahead.Value.x - east.x) > maxSecond + (building.Plot.width - building.Area.width) / 2f) {
                    if (west.x - back.Value.x < ahead.Value.x - east.x) {
                        ahead = null;
                    } else {
                        back = null;
                    }
                }

                // Участки групп садика тянутся вдоль всего проезда, а у школы он кончается за площадью перед входом
                float reach = building.Kind == BuildingKind.School ? 0.7f : 1f;
                if (back.HasValue || ahead.HasValue) {
                    _block.LotExits.Add(new CityDrive { Points = new List<Vector2> { back ?? Vector2.Lerp(east, west, reach), ahead ?? Vector2.Lerp(west, east, reach) } });
                }
            }
        }

        private Vector2? FindGateRoad(CityBuilding building, Vector2 from, Vector2 way, List<List<Vector2>> roads, float maxLength) {
            for (float along = 0f; along < maxLength; along += 0.5f) {
                Vector2 point = from + way * along;
                RectInt slot = GetSlot(point);
                if (_block.Buildings.Any(b => b != building && b.Area.Overlaps(slot)) || _block.Parts.Any(p => !p.Area.Overlaps(building.Area) && p.Area.Overlaps(slot))) {
                    return null;
                }

                if (roads.Any(r => CityCurve.IsNear(r, point, 0.6f))) {
                    return point;
                }
            }

            return null;
        }

        // Стоянка для посетителей у края больницы
        public void AddLot(Vector2Int size) {
            const int margin = 2, gap = 8, maxToStreet = 30;
            BlockField free = _land.Erode(margin);
            _block.Buildings.ForEach(b => free.Fill(new RectInt(b.Area.position - Vector2Int.one * gap, b.Area.size + 2 * gap * Vector2Int.one), false));
            foreach (Side side in new[] { Side.South, Side.North }) {
                Vector2Int normal = BlockEdge.GetNormal(side);
                if (free.FindPlace(size, 2, p => -Vector2.Dot(p.center, normal)) is { } lot && FindStreetFromLot(lot.center, normal) is { } street && Vector2.Distance(street, lot.center) < maxToStreet) {
                    _block.Lots.Add(lot);
                    if (LinkLot(lot, normal)) {
                        return;
                    }

                    _block.Lots.Clear();
                    _block.LotExits.Clear();
                }
            }
        }

        // У стоянки въезд с одного конца, выезд с другого
        private void LinkLots() {
            foreach (RectInt lot in _block.Lots) {
                CityBuilding mall = _block.Buildings.First(b => b.Kind is BuildingKind.Mall or BuildingKind.Supermarket);
                _lockedMall = LinkLot(lot, BlockEdge.GetNormal(mall.Shops.Value)) ? null : mall;
            }
        }

        // false — у стоянки не вышло отдельных въезда и выезда
        private bool LinkLot(RectInt lot, Vector2 normal) {
            const int inset = 5;
            Vector2 along = new(Mathf.Abs(normal.y), Mathf.Abs(normal.x));
            float half = Vector2.Dot(along, lot.size) / 2f - inset;
            int links = 0;
            foreach (int sign in new[] { -1, 1 }) {
                Vector2 start = lot.center + along * (half * sign);
                if ((FindStreetFromLot(start, normal) ?? FindStreetFromLot(start, along * sign)) is { } street) {
                    _block.LotExits.Add(new CityDrive { Points = new List<Vector2> { start, street } });
                    links++;
                }
            }

            return links > 1;
        }

        private static RectInt GetSlot(Vector2 point) => new(Vector2Int.FloorToInt(point - Vector2.one * HalfDrive), Vector2Int.one * (2 * HalfDrive));

        private Vector2? FindStreetFromLot(Vector2 from, Vector2 way) {
            const float maxLength = 75f;
            List<List<Vector2>> roads = _block.Streets.Select(s => s.Points).Concat(_block.Drives.Concat(_block.Exits).Select(d => d.Points)).ToList();
            for (float along = HalfDrive; along < maxLength; along += 0.5f) {
                Vector2 point = from + way * along;
                if (_plan.Ground.Has(point, GroundFlags.Water | GroundFlags.Track) || _block.Buildings.Any(b => b.Area.Overlaps(GetSlot(point)))) {
                    return null;
                }

                if (roads.Any(r => CityCurve.IsNear(r, point, 0.6f))) {
                    return point;
                }
            }

            return null;
        }

        // Самое большое место посередине отдано саду, остальное площадкам
        private void FillCore(bool needsKindergarten) {
            BlockField core = _yard.Erode(HalfDrive + 1);
            _block.Core = core.FindParts(60).OrderByDescending(p => p.Count()).FirstOrDefault()?.Trace(2.2f);
            if (_block.Core == null) {
                _block.Yard = YardKind.Small;
                return;
            }

            BlockField free = _yard.Erode(HalfDrive + PocketDepth + 3);
            Vector2 center = core.GetCenter();
            if (needsKindergarten && core.FindPlace(KindergartenPlot, 2, p => Vector2.Distance(p.center, center)) is { } plot) {
                _block.Yard = YardKind.Kindergarten;
                AddPublic(plot, BuildingKind.Kindergarten, KindergartenGenerator.Size, 2, "Детский сад");
                Take(free, plot);
            } else if (free.Count() > 2200 && _random.Chance(0.3f) && free.FindPlace(new Vector2Int(24, 14 + CityCells.GetOverhang(2)), 2, p => Vector2.Distance(p.center, center)) is { } club) {
                _block.Yard = YardKind.Club;
                CityBuilding building = new() { Kind = BuildingKind.CultureHouse, Area = new RectInt(club.xMin, club.yMin, 24, 14), Storeys = _random.Range(1, 2), Name = "Дом кружков", Entrances = Side.South };
                _plan.Buildings.Add(building);
                _block.Buildings.Add(building);
                Take(free, club);
            } else {
                _block.Yard = core.Count() > 3500 ? YardKind.Garden : core.Count() > 1200 ? YardKind.Ordinary : YardKind.Small;
            }

            TryAddPart(YardPartKind.Playground, new Vector2Int(18, 14), 0.35f);
            TryAddPart(YardPartKind.SportGround, new Vector2Int(26, 14), 0.5f);
            TryAddPart(YardPartKind.Garden, new Vector2Int(34, 30), 0f);
            TryAddPart(YardPartKind.Playground, new Vector2Int(14, 12), 0.5f);

            void TryAddPart(YardPartKind kind, Vector2Int size, float scatter) {
                Vector2 near = center + new Vector2(_random.Range(-scatter, scatter) * _land.Width, _random.Range(-scatter, scatter) * _land.Height) * 0.6f;
                if (free.FindPlace(size, 2, p => Vector2.Distance(p.center, near)) is { } place) {
                    _block.Parts.Add(new CityYardPart { Kind = kind, Area = place });
                    Take(free, place);
                }
            }
        }

        private static void Take(BlockField free, RectInt area) => free.Fill(new RectInt(area.position - Vector2Int.one * 4, area.size + Vector2Int.one * 8), false);

        private void AddPublic(RectInt plot, BuildingKind kind, Vector2Int tiles, int storeys, string name) {
            CityBuilding building = CreatePublic(plot, kind, tiles, storeys, name);
            _plan.Buildings.Add(building);
            _block.Buildings.Add(building);
        }

        // Здание у дальнего края своего участка
        public static CityBuilding CreatePublic(RectInt plot, BuildingKind kind, Vector2Int tiles, int storeys, string name) {
            const int behind = 5;
            Vector2Int size = new(Mathf.CeilToInt(tiles.x / (float)CityCells.TilesPerMeter), Mathf.CeilToInt(tiles.y / (float)CityCells.TilesPerMeter));
            return new CityBuilding { Kind = kind, Area = new RectInt(plot.xMin + (plot.width - size.x) / 2, plot.yMax - behind - size.y, size.x, size.y), Storeys = storeys, Name = name, Plot = plot, Entrances = Side.South };
        }

        // Машины стоят поперёк проезда со стороны двора, между карманами растут деревья
        private void AddPockets() {
            const int corner = 7, tree = 5, minLength = 10, maxLength = 28;
            const float straight = 1.5f;
            for (int i = 1; i < _ring.Count; i++) {
                Vector2 from = _ring[i - 1], to = _ring[i], way = to - from;
                bool isAlongX = Mathf.Abs(way.y) < straight && Mathf.Abs(way.x) > minLength, isAlongY = Mathf.Abs(way.x) < straight && Mathf.Abs(way.y) > minLength;
                if (!isAlongX && !isAlongY) {
                    continue;
                }

                // Двор слева по ходу. С другой стороны проезда машины встают, если там нет подъездов
                Vector2 inward = Vector2.Perpendicular(way.normalized);
                foreach (int sign in new[] { 1, -1 }) {
                    float length = way.magnitude;
                    for (float along = corner; along + minLength < length - corner;) {
                        float pocket = Mathf.Min(_random.Range(minLength, maxLength), length - corner - along);
                        Vector2 a = from + way.normalized * along + inward * (sign * HalfDrive), b = from + way.normalized * (along + pocket) + inward * (sign * (HalfDrive + PocketDepth));
                        Vector2Int min = Vector2Int.RoundToInt(Vector2.Min(a, b)), max = Vector2Int.RoundToInt(Vector2.Max(a, b));
                        RectInt area = new(min, max - min);
                        along += pocket + tree;
                        if (IsFreePocket(area, sign > 0)) {
                            _block.Pockets.Add(area);
                        }
                    }
                }
            }
        }

        private bool IsFreePocket(RectInt area, bool isInside) {
            const int toWall = 12, toExit = 5;
            RectInt wide = new(area.position - Vector2Int.one * toWall, area.size + 2 * toWall * Vector2Int.one);
            bool isOnLand = area.GetCells().All(c => _land.Has(c.x, c.y));
            return isOnLand && (isInside ? area.GetCells().All(c => _yard.Has(c.x, c.y)) : !_houses.Solid.Any(s => s.Overlaps(wide))) && !_block.Pockets.Any(p => p.Overlaps(area)) &&
                !_block.Buildings.Any(b => b.Area.Overlaps(area) || b.Plot.Overlaps(area)) && !_block.Parts.Any(p => p.Area.Overlaps(area)) && !_exits.Any(e => CityCurve.GetNearest(new List<Vector2> { e.from, e.to }, area.center).distance < toExit + Mathf.Max(area.width, area.height) / 2f);
        }

        private void AddFootways() {
            const int most = 4;
            const float maxLength = 70f, toExit = 22f, apart = 40f;
            List<Vector2> starts = new();
            foreach ((Vector2 from, Vector2 to, Side _) in FindWays(2, maxLength).OrderBy(w => Vector2.Distance(w.from, w.to)).ToList()) {
                if (starts.Count >= most) {
                    break;
                }

                if (_exits.All(e => Vector2.Distance(e.from, from) > toExit) && starts.All(s => Vector2.Distance(s, from) > apart)) {
                    starts.Add(from);
                    _block.Footways.Add(new List<Vector2> { from, to });
                }
            }

            // Через двор дорожки сходятся у сада или площадки
            Vector2 middle = _block.Parts.Where(p => p.Kind == YardPartKind.Garden).Concat(_block.Parts).Select(p => p.Area.center).DefaultIfEmpty(_yard.GetCenter()).First();
            foreach (Vector2 start in starts) {
                List<Vector2> path = new() { start, middle };
                if (_block.Core != null && !_block.Buildings.Any(b => b.Plot.width > 0 || b.Kind == BuildingKind.CultureHouse)) {
                    _block.Footways.Add(path);
                }
            }
        }
    }
}
