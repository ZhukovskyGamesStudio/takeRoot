using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Тепловые пункты, трансформаторы и газовые шкафы. Ставятся в уже готовый город, туда, где осталось место
    public class CityUtilityPlacer {
        private const GroundFlags Blockers = GroundFlags.Water | GroundFlags.Shore | GroundFlags.Track | GroundFlags.Street | GroundFlags.Reserved | GroundFlags.Building;
        private const float DriveWidth = 6f;

        // Проверки ниже считают от середины до середины, запас — на то, что дом в игре встанет чуть иначе
        private const float HeatReach = 340f, TransformerReach = 245f, KioskReach = 290f;
        private const int MinHeatPoints = 8, MaxHeatPoints = 12;

        // Лучше у самой дороги, но у неё бывает занято
        private static readonly float[] Setbacks = { 2.5f, 6f, 10f };
        private static readonly Vector2Int HeatPointSize = new(12, 8), TransformerSize = new(6, 6), KioskSize = new(3, 2), CabinetSize = new(2, 1);

        private readonly CityPlan _plan;

        // Огороды частных домов, проезды перед подъездами и земля, закрытая крышами: клетки те же, что у CityGround
        private readonly bool[] _isTaken;

        public CityUtilityPlacer(CityPlan plan) {
            _plan = plan;
            _isTaken = new bool[plan.Ground.Width * plan.Ground.Height];
            foreach (CityBuilding building in _plan.Buildings) {
                if (building.Kind == BuildingKind.PrivateHouse) {
                    TakePrivatePlot(building);
                    continue;
                }

                Take(new RectInt(building.Area.xMin, building.Area.yMax, building.Area.width, CityCells.GetOverhang(building.Storeys)));
                if (CityCells.IsApartments(building)) {
                    Take(GetPorchZone(building));
                }
            }
        }

        private void Take(RectInt area) {
            foreach (int cell in GetGroundCells(area)) {
                _isTaken[cell] = true;
            }
        }

        // Проезд к подъездам клетка прокладывает сама, если его нет на карте
        private static RectInt GetPorchZone(CityBuilding house) {
            const int depth = 14, turn = 10;
            RectInt area = house.Area;
            if (!CityCells.IsEndOn(house)) {
                return new RectInt(area.xMin - turn, area.yMin - depth, area.width + 2 * turn, depth);
            }

            int west = house.Yard != Side.East ? depth : 0, east = house.Yard != Side.West ? depth : 0;
            return new RectInt(area.xMin - west, area.yMin, area.width + west + east, area.height);
        }

        public void Place() {
            AddHeatPoints();
            List<Vector2> flats = _plan.Buildings.Where(b => CityCells.IsApartments(b) || CityCells.IsPublic(b) || b.Kind == BuildingKind.Supermarket).Select(b => b.Area.center).ToList();
            Cover(BuildingKind.Transformer, TransformerSize, flats, TransformerReach, GetCenters(BuildingKind.Transformer));
            List<Vector2> homes = GetCenters(BuildingKind.PrivateHouse);
            Cover(BuildingKind.TransformerKiosk, KioskSize, homes, KioskReach, GetCenters(BuildingKind.Transformer));
            AddGasCabinets();
        }

        private List<Vector2> GetCenters(BuildingKind kind) => _plan.Buildings.Where(b => b.Kind == kind).Select(b => b.Area.center).ToList();

        // По одному на квартал многоэтажек, а потом ещё, пока не дотянутся до всех
        private void AddHeatPoints() {
            List<CityBuilding> heated = _plan.Buildings.Where(b => CityCells.IsApartments(b) || CityCells.IsPublic(b)).ToList();
            List<Vector2> added = Cover(BuildingKind.HeatPoint, HeatPointSize, heated.Select(b => b.Area.center).ToList(), HeatReach, new List<Vector2>(), MaxHeatPoints);
            List<Vector2> places = null;
            foreach (List<Vector2> homes in heated.GroupBy(b => _plan.Ground.GetRegion(b.Area.center)).OrderByDescending(g => g.Sum(b => b.Residents)).Select(g => g.Select(b => b.Area.center).ToList())) {
                if (added.Count >= MinHeatPoints) {
                    return;
                }

                int region = _plan.Ground.GetRegion(homes[0]);
                if (added.Any(a => _plan.Ground.GetRegion(a) == region)) {
                    continue;
                }

                places ??= FindPlaces(HeatPointSize, true);
                Vector2 middle = homes.Aggregate(Vector2.zero, (sum, home) => sum + home) / homes.Count;
                List<Vector2> own = places.Where(p => _plan.Ground.GetRegion(p) == region && IsFree(p, HeatPointSize, true, false)).ToList();
                if (own.Count > 0) {
                    added.Add(Add(BuildingKind.HeatPoint, HeatPointSize, own.OrderBy(p => (p - middle).sqrMagnitude).First()));
                }
            }
        }

        // Шкаф один на квартал, где есть чем пользоваться: в девятиэтажках плиты электрические
        private void AddGasCabinets() {
            List<Vector2> places = FindPlaces(CabinetSize, false);
            foreach (IGrouping<int, Vector2> homes in _plan.Buildings.Where(CityUtilitiesPlanner.HasGas).Select(b => b.Area.center).GroupBy(c => _plan.Ground.GetRegion(c)).OrderBy(g => g.Key)) {
                Vector2 middle = homes.Aggregate(Vector2.zero, (sum, home) => sum + home) / homes.Count();
                List<Vector2> own = places.Where(p => _plan.Ground.GetRegion(p) == homes.Key).ToList();
                if (own.Count > 0) {
                    Add(BuildingKind.GasCabinet, CabinetSize, own.OrderBy(p => (p - middle).sqrMagnitude).First());
                }
            }
        }

        // Ставит столько построек, чтобы у каждого потребителя одна была в пределах reach
        private List<Vector2> Cover(BuildingKind kind, Vector2Int size, List<Vector2> consumers, float reach, List<Vector2> existing, int max = int.MaxValue) {
            List<Vector2> waiting = consumers.Where(c => !existing.Any(e => IsWithin(e, c, reach))).ToList();
            if (waiting.Count == 0) {
                return new List<Vector2>();
            }

            List<Vector2> places = FindPlaces(size, size.y > KioskSize.y), chosen = Choose(places, waiting, reach, max);
            if (waiting.Any(c => !chosen.Any(p => IsWithin(p, c, reach)))) {
                places.AddRange(FindPlaces(size, size.y > KioskSize.y, true));
                chosen = Choose(places, waiting, reach, max);
            }

            return chosen.Select(p => Add(kind, size, p)).ToList();
        }

        // Каждая следующая — там, где без неё больше всего. Потом первые, поставленные наугад, переезжают поудобнее
        private static List<Vector2> Choose(List<Vector2> places, List<Vector2> consumers, float reach, int max) {
            const int rounds = 12;
            // Кого раз за разом обходят, тот становится важнее
            const float neglected = 1.7f;
            float[] weights = consumers.Select(_ => 1f).ToArray();
            List<Vector2> chosen = new(), best = null;
            int fewest = int.MaxValue;
            while (chosen.Count < max && FindBest(places, consumers, weights, chosen, reach) is { } place) {
                chosen.Add(place);
            }

            for (int round = 0; round < rounds; round++) {
                bool isMoved = false;
                for (int i = chosen.Count - 1; i >= 0; i--) {
                    Vector2 old = chosen[i];
                    chosen.RemoveAt(i);
                    // Без неё все и так при своих — значит, лишняя
                    if (FindBest(places, consumers, weights, chosen, reach) is { } better) {
                        chosen.Insert(i, better);
                        isMoved |= better != old;
                    }
                }

                int left = 0;
                for (int i = 0; i < consumers.Count; i++) {
                    if (!chosen.Any(p => IsWithin(p, consumers[i], reach))) {
                        weights[i] *= neglected;
                        left++;
                    }
                }

                if (left < fewest || left == fewest && chosen.Count < best.Count) {
                    fewest = left;
                    best = chosen.ToList();
                }

                if (left == 0 && !isMoved || chosen.Count < max && left > 0) {
                    break;
                }
            }

            return best;
        }

        // Где новая постройка достанет до самых важных из тех, кому ещё не хватает. null — ставить незачем
        private static Vector2? FindBest(List<Vector2> places, List<Vector2> consumers, float[] weights, List<Vector2> chosen, float reach) {
            // Вплотную к середине кучки домов лучше, чем на краю
            const float full = 1.2f, edge = 0.4f;
            List<(Vector2 point, float weight)> waiting = consumers.Select((c, i) => (c, weights[i])).Where(c => !chosen.Any(p => IsWithin(p, c.c, reach))).ToList();
            Vector2? best = null;
            float bestScore = 0f;
            // Зовётся миллионы раз, поэтому без обёрток Vector2
            float square = reach * reach;
            (float x, float y, float weight)[] needy = waiting.Select(w => (w.point.x, w.point.y, w.weight)).ToArray();
            foreach (Vector2 place in places) {
                float score = 0f, placeX = place.x, placeY = place.y;
                for (int i = 0; i < needy.Length; i++) {
                    float x = placeX - needy[i].x, y = placeY - needy[i].y, distance = x * x + y * y;
                    if (distance <= square) {
                        score += needy[i].weight * (full - distance / square * edge);
                    }
                }

                if (score > bestScore) {
                    best = place;
                    bestScore = score;
                }
            }

            return best;
        }

        private static bool IsWithin(Vector2 a, Vector2 b, float reach) => (a - b).sqrMagnitude <= reach * reach;

        // Свободные места у дорог, не чаще одного на квадрат thin на thin. Где тесно, встают и сбоку от дороги, и у большой улицы
        private List<Vector2> FindPlaces(Vector2Int size, bool isBuilding, bool isCramped = false) {
            const float step = 7f, thin = 20f, minFacing = 0.8f;
            HashSet<Vector2Int> taken = new();
            List<Vector2> places = new();
            foreach ((List<Vector2> points, float width) in _plan.Drives.Select(d => (d.Points, DriveWidth)).Concat(_plan.Streets.Where(s => isCramped || s.Kind != StreetKind.Main).Select(s => (s.Points, s.Width)))) {
                CityWalk walk = new(points);
                for (float along = step; along < walk.Length; along += step) {
                    (Vector2 point, Vector2 direction) = walk.GetPoint(along);
                    foreach (int side in new[] { -1, 1 }) {
                        Vector2 normal = Vector2.Perpendicular(direction) * side;
                        // Дверь смотрит на нас, значит, дорога должна быть перед ней
                        if (isBuilding && normal.y < (isCramped ? -minFacing : minFacing)) {
                            continue;
                        }

                        float reach = Mathf.Abs(normal.x) * size.x / 2f + Mathf.Abs(normal.y) * size.y / 2f;
                        foreach (float toRoad in Setbacks) {
                            Vector2 center = GetArea(point + normal * (width / 2f + toRoad + reach), size).center;
                            if (!taken.Contains(Vector2Int.FloorToInt(center / thin)) && IsFree(center, size, isBuilding, isCramped)) {
                                taken.Add(Vector2Int.FloorToInt(center / thin));
                                places.Add(center);
                                break;
                            }
                        }
                    }
                }
            }

            return places;
        }

        // Постройка, зашедшая углом в соседний квартал, не досталась бы ни одному
        private bool IsInOneBlock(RectInt area) => _plan.GetBlock(area.center) is { } block && new Vector2[] { area.min, area.max, new(area.xMin, area.yMax), new(area.xMax, area.yMin) }.All(c => _plan.GetBlock(c) == block);

        private bool IsFree(Vector2 center, Vector2Int size, bool isBuilding, bool isCramped) {
            const int gap = 1;
            int toHouse = isCramped ? 4 : 6;
            RectInt area = GetArea(center, size), whole = Expand(area, 2);
            if (isBuilding) {
                // Крыша нарисована поверх земли за постройкой
                whole.yMax = area.yMax + CityCells.GetOverhang(1);
            }

            return _plan.Ground.IsFree(Expand(area, gap), Blockers) && _plan.Ground.GetRegion(center) > 0 && IsInOneBlock(whole) && _plan.Ground.IsFree(Expand(area, toHouse), GroundFlags.Building) &&
                (!isBuilding || _plan.Ground.IsFree(new RectInt(area.xMin, area.yMax, area.width, whole.yMax - area.yMax), Blockers)) && !GetGroundCells(area).Any(c => _isTaken[c]);
        }

        private IEnumerable<int> GetGroundCells(RectInt area) {
            const int size = CityGround.CellSize;
            for (int y = Mathf.Max(0, area.yMin / size); y <= Mathf.Min(_plan.Ground.Height - 1, (area.yMax - 1) / size); y++) {
                for (int x = Mathf.Max(0, area.xMin / size); x <= Mathf.Min(_plan.Ground.Width - 1, (area.xMax - 1) / size); x++) {
                    yield return y * _plan.Ground.Width + x;
                }
            }
        }

        private Vector2 Add(BuildingKind kind, Vector2Int size, Vector2 center) {
            CityBuilding building = new() { Kind = kind, Area = GetArea(center, size) };
            _plan.Buildings.Add(building);
            _plan.Ground.DrawRect(building.Area, GroundFlags.Building);
            return building.Area.center;
        }

        private static RectInt GetArea(Vector2 center, Vector2Int size) => new(Mathf.RoundToInt(center.x - size.x / 2f), Mathf.RoundToInt(center.y - size.y / 2f), size.x, size.y);

        private static RectInt Expand(RectInt area, int by) => new(area.position - Vector2Int.one * by, area.size + 2 * by * Vector2Int.one);

        // До каких пор растёт участок частного дома, если ему никто не мешает: до улицы, вглубь дальше.
        // Между двумя улицами неясно, к какой дом повернётся: занято и так, и так
        private void TakePrivatePlot(CityBuilding house) {
            const int aside = 13, front = 15, back = 26, near = 60;
            const float unsure = 6f;
            Vector2 center = house.Area.center;
            List<Vector2> ways = new();
            foreach (CityStreet street in _plan.Streets.Where(s => CityCurve.IsNear(s.Points, center, near))) {
                ways.Add(CityCurve.GetPoint(street.Points, CityCurve.GetNearest(street.Points, center).along).point - center);
            }

            float nearest = ways.Select(w => w.magnitude).DefaultIfEmpty(0f).Min();
            foreach (Vector2 way in ways.DefaultIfEmpty(Vector2.down).Where(w => w.magnitude <= nearest + unsure)) {
                bool isAcross = Mathf.Abs(way.x) > Mathf.Abs(way.y);
                int left = !isAcross ? aside : way.x < 0f ? front : back, down = isAcross ? aside : way.y < 0f ? front : back;
                RectInt plot = new();
                plot.SetMinMax(house.Area.min - new Vector2Int(left, down), house.Area.max + new Vector2Int(isAcross ? front + back - left : aside, isAcross ? aside : front + back - down));
                Take(plot);
            }
        }
    }
}
