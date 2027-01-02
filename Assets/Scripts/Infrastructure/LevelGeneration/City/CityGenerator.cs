using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    // Город на тридцать тысяч. Сначала река, ручьи с прудами и железная дорога, по ним — направления улиц,
    // большие улицы режут землю на куски, и куски заселяются, пока не наберётся население.
    // Образец — Жуковский и другие спутники Москвы и Петербурга, замеры в Tools/CityReference/README.md
    public class CityGenerator {
        private const int Width = 7400, Height = 6400;
        private const int TargetPopulation = 30000;
        private const int TownStep = 40;
        private const float TownRadius = 2350f;
        // В городах у Москвы и Питера без асфальта осталась одна улица из пяти
        private const float DirtChance = 0.35f;
        private const float PeoplePerHectare = 200f, MaxInFlats = 29600f;
        private const float PeoplePerPrivateHectare = 14f;
        private const int SparePopulation = 250, MinInPrivate = 600;
        // Насколько улицы центра отклоняются от линейки: рядам домов это мешало, кварталам косая улица не страшна
        private const float RowsCenterTurn = 0.25f, BlocksCenterTurn = 0.85f;
        private const float IndustryHectares = 130f, MaxBuiltUpHectares = 48f;

        private readonly Random _random;
        private readonly CityPlan _plan = new() { Area = new RectInt(0, 0, Width, Height) };
        private readonly CityNature _nature;
        private readonly CityBlockFiller _filler;
        private readonly bool _hasBlocks;
        private CityStreetTracer _tracer;
        private CityBlockBuilder _blocks;
        private readonly List<CityRegion> _private = new();

        // Кварталы с жильём
        private readonly List<CityRegion> _built = new();
        private List<CityRegion> _regions;
        private float[,] _town;
        private List<Vector2> _bank;
        private Vector2 _hospital;
        private float _noise;

        // Карта кварталов. Нужна тем, кто режет готовый город на клетки
        public CityBlockMap BlockMap => _blocks?.Map;

        // hasBlocks — новая раскладка кварталами. Постройка в игре пока умеет только старую
        public CityGenerator(int seed, bool hasBlocks = false) {
            _hasBlocks = hasBlocks;
            _random = new Random(seed);
            _plan.Ground = new CityGround(_plan.Area);
            _nature = new CityNature(_random, _plan);
            _filler = new CityBlockFiller(_random, _plan, hasBlocks);
        }

        public CityPlan Generate() {
            _noise = _random.Range(0f, 1000f);
            _plan.Center = new Vector2(Width / 2f + _random.Range(-250f, 250f), Height / 2f + _random.Range(-200f, 200f));
            _nature.Create();
            FindTown();
            CityDirections directions = new(_random, _plan.Area, _plan.Center, _hasBlocks ? BlocksCenterTurn : RowsCenterTurn, _nature.River, _nature.Railway);
            _tracer = new CityStreetTracer(_random, _plan, directions);
            _tracer.AddMainStreets();
            _tracer.AddDistrictStreets(IsInTown);
            _regions = _plan.Ground.FindRegions(GroundFlags.Water | GroundFlags.Shore | GroundFlags.Track | GroundFlags.Street, IsInTown);
            HashSet<int> reachable = _plan.Ground.FindReach(_plan.Center).Regions;
            _regions.RemoveAll(r => !reachable.Contains(r.Id));

            if (_hasBlocks) {
                _blocks = new CityBlockBuilder(_random, _plan, directions, _filler);
                _hospital = _plan.Center;
            } else {
                BuildCenter();
            }

            BuildStation();
            Vector2 factory = BuildIndustry();
            BuildApartments(factory);
            BuildPrivateSector();
            BuildGarages();
            TrimStreets();
            NameStreets();
            BuildOutskirts();
            FindCentralStreets();
            _blocks?.Finish();
            _filler.AddRoadside();
            new CityUtilitiesPlanner(_plan).Create();
            NumberBuildings();
            return _plan;
        }

        private void NumberBuildings() {
            for (int i = 0; i < _plan.Buildings.Count; i++) {
                _plan.Buildings[i].Id = i + 1;
            }
        }

        private void FindTown() {
            _bank = _nature.River.Where((_, i) => i % 4 == 0).ToList();
            _town = new float[Width / TownStep + 2, Height / TownStep + 2];
            for (int x = 0; x < _town.GetLength(0); x++) {
                for (int y = 0; y < _town.GetLength(1); y++) {
                    _town[x, y] = GetTownDepth(new Vector2(x, y) * TownStep);
                }
            }
        }

        private bool IsInTown(Vector2 point) {
            if (!_plan.Ground.Contains(point)) {
                return false;
            }

            int x = (int)point.x / TownStep, y = (int)point.y / TownStep;
            float right = point.x / TownStep - x, up = point.y / TownStep - y;
            return Mathf.Lerp(Mathf.Lerp(_town[x, y], _town[x + 1, y], right), Mathf.Lerp(_town[x, y + 1], _town[x + 1, y + 1], right), up) > 0f;
        }

        // Край города неровный, вдоль железной дороги город вытянут. Через большую реку он не перебирается
        private float GetTownDepth(Vector2 point) {
            CityWater river = _plan.Water[0];
            Vector2 offset = point - _plan.Center, along = Vector2.Perpendicular(_nature.StationSide);
            float distance = new Vector2(Vector2.Dot(offset, along) / 1.2f, Vector2.Dot(offset, _nature.StationSide) * 1.05f).magnitude;
            float depth = TownRadius * Mathf.Lerp(0.55f, 1.35f, Mathf.PerlinNoise(point.x / 800f + _noise, point.y / 800f + _noise)) - distance;
            return river.Width < 100f ? depth : Mathf.Min(depth, GetBankDistance(point));
        }

        // На другом берегу меньше нуля
        private float GetBankDistance(Vector2 point) {
            (float distance, float along) = CityCurve.GetNearest(_bank, point);
            (Vector2 bank, Vector2 direction) = CityCurve.GetPoint(_bank, along);
            Vector2 side = Vector2.Perpendicular(direction);
            return Vector2.Dot(point - bank, side) > 0f == Vector2.Dot(_plan.Center - bank, side) > 0f ? distance : -distance;
        }

        // Всё, ради чего едут в центр, стоит вокруг главного перекрёстка
        private void BuildCenter() {
            Reserve(BlockKind.Square, "Площадь Ленина", new Vector2Int(_random.Range(120, 150), _random.Range(105, 125)), _plan.Center, _filler.FillSquare);
            Reserve(BlockKind.Trade, "Торговый центр", new Vector2Int(130, 105), _plan.Center, _filler.FillTrade);
            Reserve(BlockKind.Trade, "Рынок", new Vector2Int(120, 90), _plan.Center, _filler.FillMarket);
            Vector2 park = Reserve(BlockKind.Park, "Городской парк", new Vector2Int(_random.Range(250, 330), _random.Range(200, 260)), _plan.Center + GetRandomOffset(350f), _filler.FillPark);
            Reserve(BlockKind.Stadium, "Стадион", new Vector2Int(180, 125), park, _filler.FillStadium);
            _hospital = Reserve(BlockKind.Hospital, "Районная больница", new Vector2Int(_random.Range(200, 260), _random.Range(170, 220)), _plan.Center + GetRandomOffset(900f), _filler.FillHospital);
        }

        private void BuildStation() {
            Vector2 front = _nature.Station + _nature.StationSide * 75f;
            Reserve(BlockKind.Station, "Вокзал", new Vector2Int(120, 80), front, _filler.FillStation);
            _filler.AddPlatforms(_nature.Railway, _nature.Station);
        }

        // После домов: иначе гаражи перегородили бы улицы
        private void BuildGarages() {
            int garages = _random.Range(7, 11);
            for (int i = 0; i < garages; i++) {
                float along = CityCurve.GetNearest(_nature.Railway, _nature.Station).along + _random.Range(-1900f, 1900f);
                (Vector2 point, Vector2 direction) = CityCurve.GetPoint(_nature.Railway, along);
                Vector2 side = Vector2.Perpendicular(direction) * (_random.Chance(0.5f) ? 70f : -70f);
                Reserve(BlockKind.Garages, null, new Vector2Int(_random.Range(110, 200), _random.Range(60, 100)), point + side, _filler.FillGarages, false);
            }
        }

        // Заводы стоят у путей подальше от площади, к большим идут свои ветки
        private Vector2 BuildIndustry() {
            float hectares = 0f;
            List<CityRegion> chosen = new();
            int hospital = _plan.Ground.GetRegion(_hospital);
            foreach (CityRegion region in _regions.Where(r => r.Id != hospital && r.Hectares > 3f && r.Hectares < MaxBuiltUpHectares && Vector2.Distance(r.Center, _plan.Center) > 600f)
                         .OrderBy(r => CityCurve.GetNearest(_nature.Railway, r.Center).distance + _random.Range(0f, 700f)).ToList()) {
                if (hectares > IndustryHectares) {
                    break;
                }

                hectares += region.Hectares;
                chosen.Add(region);
                _regions.Remove(region);
            }

            foreach (CityRegion region in chosen.OrderByDescending(r => r.Hectares).Take(3)) {
                if (CityCurve.GetNearest(_nature.Railway, region.Center).distance < 700f) {
                    _nature.AddFactoryTrack(region.Center);
                }
            }

            foreach (CityRegion region in chosen) {
                if (region.Hectares > 14f) {
                    _tracer.AddLocalStreets(region, 300f, new Vector2(260f, 420f), StreetKind.Local, _random.Chance(0.5f)).ForEach(s => s.IsRural = true);
                }

                _filler.FillIndustry(region);
            }

            return chosen.Count > 0 ? chosen.OrderByDescending(r => r.Hectares).First().Center : _nature.Station;
        }

        // Многоэтажки растут не сплошь, а кучками: центр, посёлок при заводе и микрорайон на отшибе
        private void BuildApartments(Vector2 factory) {
            Vector2 suburb = _regions.Where(r => IsForApartments(r) && Vector2.Distance(r.Center, factory) > 900f).OrderBy(r => Mathf.Abs(Vector2.Distance(r.Center, _plan.Center) - 1050f) + _random.Range(0f, 300f))
                .Select(r => r.Center).DefaultIfEmpty(_plan.Center).First();
            const float last = 3000f;
            bool hasPanels = _random.Chance(0.85f);
            int population = _random.Range(28500, 28900), microdistricts = 0;
            List<CityRegion> waiting = _regions.Where(IsForApartments).OrderBy(r => GetApartmentDistance(r.Center) + (_hasBlocks && IsNarrow(r) ? last : 0f)).ToList();
            while (_plan.Population < population && TakeBesideTown(waiting) is { } region) {

                // Последний квартал не должен съесть весь частный сектор
                if (_plan.Population + region.Hectares * PeoplePerHectare > MaxInFlats) {
                    continue;
                }

                _regions.Remove(region);
                _built.Add(region);
                BlockKind block = GetApartmentBlock(region.Center);
                if (_hasBlocks) {
                    _blocks.Build(region, block);
                    if (block is not (BlockKind.OldCenter or BlockKind.LowRise)) {
                        _plan.Places.Add(new CityPlace { Position = region.Center, Kind = block, Name = $"{++microdistricts}-й микрорайон" });
                    }

                    continue;
                }

                bool isOld = block == BlockKind.OldCenter || block == BlockKind.LowRise;
                // Между улицами помещается ровно один двор в глубину и один-два в ширину
                _tracer.AddLocalStreets(region, isOld ? 114f : 140f, isOld ? new Vector2(135f, 270f) : new Vector2(165f, 330f), StreetKind.Local, _random.Chance(0.3f), true);
                _filler.FillApartments(region, block, isOld ? null : $"{++microdistricts}-й микрорайон");
            }

            float GetApartmentDistance(Vector2 point) => Mathf.Min(Vector2.Distance(point, _plan.Center), 550f + Vector2.Distance(point, factory) * 0.9f, 450f + Vector2.Distance(point, suburb) * 0.9f, _hasBlocks ? 350f + Vector2.Distance(point, _nature.Station) * 0.9f : float.MaxValue);

            BlockKind GetApartmentBlock(Vector2 point) {
                float toCenter = Vector2.Distance(point, _plan.Center), toFactory = Vector2.Distance(point, factory), toSuburb = Vector2.Distance(point, suburb);
                if (toCenter < 520f) {
                    return BlockKind.OldCenter;
                }

                if (toFactory < toCenter && toFactory < toSuburb) {
                    return _random.Chance(0.55f) ? BlockKind.LowRise : BlockKind.Khrushchevka;
                }

                return hasPanels && toSuburb < toCenter ? BlockKind.Panel : BlockKind.Khrushchevka;
            }
        }

        // Город растёт от уже застроенного: квартал посреди поля не начинают. null — расти некуда
        private CityRegion TakeBesideTown(List<CityRegion> waiting) {
            const float street = 60f, center = 300f;
            CityRegion next = waiting.Find(r => Vector2.Distance(Vector2.Max(r.Min, Vector2.Min(r.Max, _plan.Center)), _plan.Center) < center ||
                _built.Any(b => r.Min.x < b.Max.x + street && r.Max.x > b.Min.x - street && r.Min.y < b.Max.y + street && r.Max.y > b.Min.y - street));
            waiting.Remove(next);
            return next;
        }

        private static bool IsForApartments(CityRegion region) => region.Hectares > 4f && region.Hectares < MaxBuiltUpHectares;

        // На полосе вдоль леса или берега двор не собрать: её застраивают, только когда другого места нет
        private static bool IsNarrow(CityRegion region) {
            const float minShare = 0.55f, minSide = 190f;
            Vector2 size = region.Max - region.Min;
            return region.Hectares * 10000f < size.x * size.y * minShare || Mathf.Min(size.x, size.y) < minSide;
        }

        private void BuildPrivateSector() {
            // Немного частных домов есть в любом городе, даже если квартир хватило на всех
            int target = Mathf.Max(TargetPopulation, _plan.Population + MinInPrivate);
            List<CityRegion> waiting = _regions.Where(r => r.Hectares > 2.5f).OrderBy(r => Vector2.Distance(r.Center, _plan.Center) * _random.Range(0.8f, 1.2f)).ToList();
            while (_plan.Population < target && TakeBesideTown(waiting) is { } region) {

                // Начатый квартал застраивают целиком, поэтому слишком большой не начинают
                if (region.Hectares * PeoplePerPrivateHectare > target - _plan.Population + SparePopulation) {
                    continue;
                }

                _filler.ReservePrivateSchool(region);
                List<CityStreet> streets = _tracer.AddLocalStreets(region, _random.Range(90f, 106f), new Vector2(190f, 400f), StreetKind.Local, _random.Chance(0.3f));
                if (_hasBlocks) {
                    streets.AddRange(_blocks.SplitPrivate(region));
                }

                foreach (CityStreet street in streets) {
                    street.IsRural = true;
                    street.IsDirt = _random.Chance(DirtChance);
                }

                PaveThroughStreets(streets);

                _private.Add(region);
                _built.Add(region);
                _filler.FillPrivate(region, streets);
            }
        }

        // Асфальт не кончается посреди грунтовки: улица, в которую упирается асфальтовая, тоже заасфальтирована
        private static void PaveThroughStreets(List<CityStreet> streets) {
            const float joint = 5f;
            for (bool isPaved = true; isPaved;) {
                isPaved = false;
                foreach (CityStreet dirt in streets.Where(s => s.IsDirt)) {
                    if (streets.Any(s => !s.IsDirt && (CityCurve.IsNear(dirt.Points, s.Points[0], joint) || CityCurve.IsNear(dirt.Points, s.Points[^1], joint)))) {
                        dirt.IsDirt = false;
                        isPaved = true;
                    }
                }
            }
        }

        // Большая улица нужна только до последнего дома на ней
        private void TrimStreets() {
            foreach (CityStreet street in _plan.Streets.Where(s => s.Kind == StreetKind.District).ToList()) {
                List<Vector2> points = street.Points;
                while (points.Count > 1 && !IsUsed(points[0])) {
                    points.RemoveAt(0);
                }

                while (points.Count > 1 && !IsUsed(points[^1])) {
                    points.RemoveAt(points.Count - 1);
                }

                if (points.Count < 6) {
                    _plan.Streets.Remove(street);
                }
            }

            List<CityStreet> big = _plan.Streets.Where(s => s.Kind <= StreetKind.District).ToList();
            // Выезд из двора — тоже перекрёсток
            List<CityStreet> crossing = _hasBlocks ? _plan.Streets.Concat(_plan.Blocks.SelectMany(b => b.Drives.Concat(b.Exits).Concat(b.LotExits)).Select(d => new CityStreet { Points = d.Points, Kind = StreetKind.Driveway })).ToList() : big;
            foreach (CityStreet street in big.Where(s => s.Kind == StreetKind.District)) {
                CutTail(street, crossing);
                street.Points.Reverse();
                CutTail(street, crossing);
            }

            CityRoadMap roads = new(_plan);
            foreach (CityStreet street in _plan.Streets.Where(s => s.Kind != StreetKind.Main && !s.IsFixed).ToList()) {
                CutDeadEnd(street, roads);
                street.Points.Reverse();
                CutDeadEnd(street, roads);
                street.Points.Reverse();
            }

            CutOvershoots();
            JoinEnds(roads);
            TrimDrives(roads);
            LeadDrivesOn(roads);
            RemoveTurnarounds(roads);
            CityReach reach = _plan.Ground.FindReach(_plan.Center);
            _plan.Streets.RemoveAll(s => !s.Points.Any(reach.Contains));
            _plan.Buildings.RemoveAll(b => b.Kind is BuildingKind.PrivateHouse or BuildingKind.Shed && !HasRoad(b, reach));
            Dictionary<int, int> houses = _plan.Buildings.Where(b => b.Kind == BuildingKind.PrivateHouse).GroupBy(b => _plan.Ground.GetRegion(b.Area.center)).ToDictionary(g => g.Key, g => g.Count());
            foreach (CityRegion region in _private.Where(r => houses.GetValueOrDefault(r.Id) < r.Hectares)) {
                _plan.Ground.SetBlock(region, BlockKind.Field);
            }
        }

        // Улица, проскочившая перекрёсток на несколько метров, кончается на нём
        private void CutOvershoots() {
            const float maxTail = 16f, step = 1f, touch = 1f;
            CityRoadMap streets = new(_plan.Area);
            _plan.Streets.ForEach(s => streets.Add(s.Points));
            foreach (CityStreet street in _plan.Streets) {
                foreach (bool isStart in new[] { true, false }) {
                    float length = CityCurve.GetLength(street.Points);
                    for (float tail = 0f; tail <= maxTail && tail < length / 2f; tail += step) {
                        Vector2 point = CityCurve.GetPoint(street.Points, isStart ? tail : length - tail).point;
                        if (!streets.IsNear(point, touch, street.Points)) {
                            continue;
                        }

                        if (tail > touch) {
                            List<Vector2> rest = CityCurve.Cut(street.Points, isStart ? tail : 0f, isStart ? length : length - tail);
                            street.Points.Clear();
                            street.Points.AddRange(rest);
                        }

                        break;
                    }
                }
            }
        }

        // Дорога, не дошедшая до соседней нескольких метров, доходит до неё
        private void JoinEnds(CityRoadMap map) {
            const float maxGap = 12f, driveWidth = 6f, touch = 0.5f;
            List<(List<Vector2> points, float width)> roads = _plan.Streets.Select(s => (s.Points, s.Width)).Concat(_plan.Drives.Select(d => (d.Points, driveWidth))).ToList();
            float widest = roads.Max(r => r.width);
            foreach ((List<Vector2> points, float width) in roads.Where(r => r.points.Count > 1)) {
                foreach (bool isStart in new[] { true, false }) {
                    Vector2 end = isStart ? points[0] : points[^1], way = (end - (isStart ? points[1] : points[^2])).normalized;
                    if (map.IsNear(end, touch, points)) {
                        continue;
                    }

                    for (float along = 1f; along <= maxGap; along++) {
                        Vector2 next = end + way * along;
                        if (_plan.Ground.Has(next, GroundFlags.Building | GroundFlags.Water)) {
                            break;
                        }

                        if (!map.IsNear(next, widest / 2f, points)) {
                            continue;
                        }

                        List<Vector2> met = roads.Where(r => r.points != points && CityCurve.IsNear(r.points, next, r.width / 2f)).Select(r => r.points).FirstOrDefault();
                        if (met != null) {
                            Vector2 joint = CityCurve.GetPoint(met, CityCurve.GetNearest(met, next).along).point;
                            points.Insert(isStart ? 0 : points.Count, joint);
                            map.Add(points);
                            _plan.Ground.DrawLine(new List<Vector2> { end, joint }, width, GroundFlags.Street);
                            break;
                        }
                    }
                }
            }
        }

        // Проезд кончается у последнего подъезда, стоянки или перекрёстка, а не в траве за ними
        private void TrimDrives(CityRoadMap roads) {
            const float step = 1f, maxPoke = 13f, cap = 3f, minLength = 12f, turnaround = 14f, joint = 2.5f;
            foreach (CityDrive drive in _plan.Drives.Where(d => CityCurve.GetLength(d.Points) > turnaround).ToList()) {
                foreach (bool isStart in new[] { true, false }) {
                    float length = CityCurve.GetLength(drive.Points), tail = 0f;
                    while (tail < length && !IsNeeded(CityCurve.GetPoint(drive.Points, isStart ? tail : length - tail).point, drive.Points, roads)) {
                        tail += step;
                    }

                    // Конец, который едва зашёл в соседнюю клетку, выглядит там обрубком
                    Vector2 end = CityCurve.GetPoint(drive.Points, isStart ? tail : length - tail).point;
                    if (!roads.IsNear(end, joint, drive.Points) && !_plan.Buildings.Any(b => b.Kind == BuildingKind.Parking && IsServed(b, end))) {
                        for (float more = step; more <= maxPoke && tail + more < length; more += step) {
                            Vector2 point = CityCurve.GetPoint(drive.Points, isStart ? tail + more : length - tail - more).point;
                            if (CityCells.GetCell(point) != CityCells.GetCell(end)) {
                                tail = Mathf.Min(length, tail + more + cap);
                                break;
                            }
                        }
                    }

                    if (tail < step) {
                        continue;
                    }

                    if (length - tail < minLength) {
                        _plan.Drives.Remove(drive);
                        roads.Remove(drive.Points);
                        break;
                    }

                    List<Vector2> rest = CityCurve.Cut(drive.Points, isStart ? tail : 0f, isStart ? length : length - tail);
                    drive.Points.Clear();
                    drive.Points.AddRange(rest);
                }
            }
        }

        // Разворот остался от тупика, который потом соединили с соседним двором: теперь это огрызок в никуда
        private void RemoveTurnarounds(CityRoadMap roads) {
            const float longest = 14f, joint = 2.5f, shortestHost = 20f;
            List<List<Vector2>> near = new(), others = new();
            foreach (CityDrive drive in _plan.Drives.Where(d => CityCurve.GetLength(d.Points) <= longest).ToList()) {
                List<Vector2> turn = drive.Points;
                if (roads.IsNear(turn[0], joint, turn) && roads.IsNear(turn[^1], joint, turn)) {
                    continue;
                }

                roads.Find(Vector2.Lerp(turn[0], turn[^1], 0.5f), longest, turn, near);
                bool isAtDeadEnd = near.Any(r => CityCurve.GetLength(r) > shortestHost && new[] { r[0], r[^1] }.Any(e => CityCurve.IsNear(turn, e, joint) && IsAlone(e, r)));
                if (!isAtDeadEnd) {
                    _plan.Drives.Remove(drive);
                    roads.Remove(turn);
                }

                bool IsAlone(Vector2 end, List<Vector2> road) {
                    roads.Find(end, joint, road, others);
                    return others.All(o => o == turn);
                }
            }
        }

        // Проезд, которому немного не хватило до соседнего двора, доходит туда, можно чуть наискосок.
        // Впереди пусто: поворачивает к ближайшему проезду сбоку, и двор можно объехать кругом
        private void LeadDrivesOn(CityRoadMap roads) {
            const float maxLength = 45f, minLength = 14f, ahead = 0.985f, joint = 2.5f, width = 6f, shortestTurn = 7f, maxTurn = 30f;
            List<List<Vector2>> near = new();
            foreach (List<Vector2> points in _plan.Drives.Select(d => d.Points).Where(p => CityCurve.GetLength(p) > minLength)) {
                foreach (bool isStart in new[] { true, false }) {
                    Vector2 end = isStart ? points[0] : points[^1], way = (end - (isStart ? points[1] : points[^2])).normalized;
                    if (roads.IsNear(end, joint, points)) {
                        continue;
                    }

                    roads.Find(end, maxLength, points, near);
                    List<Vector2> exits = near.Select(r => CityCurve.GetPoint(r, CityCurve.GetNearest(r, end).along).point)
                        .Where(p => Vector2.Dot((p - end).normalized, way) > ahead && IsPassable(end, p)).OrderBy(p => (p - end).sqrMagnitude).ToList();
                    if (exits.Count == 0) {
                        // Только под прямым углом: наискосок вышел бы клин, в который машине не повернуть
                        exits = near.SelectMany(r => GetBeside(r, end, way)).Where(p => (p - end).magnitude is > shortestTurn and < maxTurn).OrderBy(p => (p - end).sqrMagnitude).Where(p => IsPassable(end, p)).Take(1).ToList();
                        if (exits.Count > 0) {
                            RoundEnd(points, isStart, way, (exits[0] - end).normalized);
                        }
                    }

                    if (exits.Count > 0) {
                        points.Insert(isStart ? 0 : points.Count, exits[0]);
                        roads.Add(points);
                        _plan.Ground.DrawLine(new List<Vector2> { end, exits[0] }, width, GroundFlags.Street);
                    }
                }
            }
        }

        // Точки дороги точно сбоку от конца проезда
        private static IEnumerable<Vector2> GetBeside(List<Vector2> road, Vector2 end, Vector2 way) {
            for (int i = 1; i < road.Count; i++) {
                float from = Vector2.Dot(road[i - 1] - end, way), to = Vector2.Dot(road[i] - end, way);
                if (from * to <= 0f && !Mathf.Approximately(from, to)) {
                    yield return Vector2.Lerp(road[i - 1], road[i], from / (from - to));
                }
            }
        }

        // Конец проезда плавно поворачивает вбок
        private static void RoundEnd(List<Vector2> points, bool isStart, Vector2 way, Vector2 turn) {
            const int parts = 8;
            const float radius = 3.5f;
            int last = isStart ? 0 : points.Count - 1;
            Vector2 corner = points[last];
            if (Vector2.Distance(corner, points[isStart ? 1 : last - 1]) <= radius) {
                return;
            }

            points.RemoveAt(last);
            for (int i = 0; i <= parts; i++) {
                float angle = Mathf.PI / 2f * i / parts;
                points.Insert(isStart ? 0 : points.Count, corner + (turn - way) * radius + way * (radius * Mathf.Sin(angle)) - turn * (radius * Mathf.Cos(angle)));
            }
        }

        private bool IsPassable(Vector2 from, Vector2 to) {
            const float wall = 4f;
            const GroundFlags solid = GroundFlags.Building | GroundFlags.Water | GroundFlags.Shore | GroundFlags.Track;
            Vector2 aside = Vector2.Perpendicular((to - from).normalized) * wall;
            for (float along = 0f; along < (to - from).magnitude; along++) {
                Vector2 point = Vector2.MoveTowards(from, to, along);
                if (IsBehindHouse(point) || _plan.Ground.Has(point, solid) || _plan.Ground.Has(point + aside, solid) || _plan.Ground.Has(point - aside, solid)) {
                    return false;
                }
            }

            return true;
        }

        // Верх дома нарисован на земле за ним: проезд уходил бы там под крышу, как в тоннель
        private bool IsBehindHouse(Vector2 point) {
            const float half = 3f;
            return _plan.Buildings.Any(b => CityCells.IsApartments(b) && point.x > b.Area.xMin - half && point.x < b.Area.xMax + half && point.y >= b.Area.yMax && point.y < b.Area.yMax + CityCells.GetOverhang(b.Storeys) + 1f);
        }

        private bool IsNeeded(Vector2 point, List<Vector2> own, CityRoadMap roads) {
            const float joint = 2.5f;
            return !_plan.Ground.Contains(point) || roads.IsNear(point, joint, own) || _plan.Buildings.Any(b => IsServed(b, point));
        }

        // Подъезды дома длинной стороной к нам внизу, у стоящего торцом сбоку. Въезд на стоянку сверху или снизу
        private static bool IsServed(CityBuilding building, Vector2 point) {
            const float reach = 14f, beside = 3f, toPorch = 5f, toBuilding = 12f, toDoors = 8f;
            RectInt area = building.Area;
            bool isAlong = point.x > area.xMin - beside && point.x < area.xMax + beside;
            if (building.Kind == BuildingKind.Parking) {
                return isAlong && point.y > area.yMin - toBuilding && point.y < area.yMax + toBuilding;
            }

            // К сараям, ларькам и чужому огороду проезд не ведут, а к гаражам подъезжают только спереди
            if (building.Kind is BuildingKind.Shed or BuildingKind.PrivateHouse or BuildingKind.Kiosk or BuildingKind.BusStop) {
                return false;
            }

            if (building.Kind == BuildingKind.Garage) {
                return isAlong && point.y > area.yMin - toBuilding && point.y < area.yMin;
            }

            // Будке хватает проезда у самых дверей
            if (building.Kind == BuildingKind.Transformer) {
                return isAlong && point.y > area.yMin - toDoors && point.y < area.yMin;
            }

            if (!CityCells.IsApartments(building)) {
                return point.x > area.xMin - toBuilding && point.x < area.xMax + toBuilding && point.y > area.yMin - toBuilding && point.y < area.yMax + toBuilding;
            }

            if (!CityCells.IsEndOn(building)) {
                return isAlong && point.y > area.yMin - reach && point.y < area.yMin;
            }

            bool isWest = point.x < area.xMin && point.x > area.xMin - reach, isEast = point.x > area.xMax && point.x < area.xMax + reach;
            return point.y > area.yMin + toPorch && point.y < area.yMax - toPorch && (isWest && building.Yard != Side.East || isEast && building.Yard != Side.West);
        }

        // Хвостик за последним перекрёстком никуда не ведёт
        private static void CutTail(CityStreet street, List<CityStreet> others) {
            const int maxTail = 9;
            const float joint = 6f;
            List<Vector2> points = street.Points;
            for (int i = 1; i <= maxTail && i < points.Count - 1; i++) {
                CityStreet met = others.Find(o => o != street && CityCurve.GetNearest(o.Points, points[^i]).distance < joint);
                if (met != null) {
                    // Выезд из двора остаётся на улице целиком
                    int extra = met.Kind == StreetKind.Driveway ? Mathf.Max(0, i - 2) : i - 1;
                    points.RemoveRange(points.Count - extra, extra);
                    return;
                }
            }
        }

        // Улица без единого дома за последним перекрёстком или въездом во двор обрывалась бы в поле
        private void CutDeadEnd(CityStreet street, CityRoadMap roads) {
            const float joint = 6f, toHouse = 34f, minLength = 40f;
            List<Vector2> points = street.Points;
            int last = points.Count - 1;
            for (; last > 0; last--) {
                Vector2 point = points[last];
                if (roads.IsNear(point, joint, points) || _plan.Buildings.Any(b => b.Kind == BuildingKind.PrivateHouse && (b.Area.center - point).sqrMagnitude < toHouse * toHouse)) {
                    break;
                }
            }

            if (last < points.Count - 1 && last > 0 && CityCurve.GetLength(points.GetRange(0, last + 1)) > minLength) {
                points.RemoveRange(last + 1, points.Count - last - 1);
            }
        }

        private static bool HasRoad(CityBuilding building, CityReach reach) {
            const int radius = 44, step = 4;
            Vector2 center = building.Area.center;
            for (int i = step; i <= radius; i += step) {
                if (reach.Contains(center + Vector2.up * i) || reach.Contains(center + Vector2.down * i) || reach.Contains(center + Vector2.left * i) || reach.Contains(center + Vector2.right * i)) {
                    return true;
                }
            }

            return false;
        }

        private bool IsUsed(Vector2 point) {
            const int reach = 48, step = 16;
            for (int x = -reach; x <= reach; x += step) {
                for (int y = -reach; y <= reach; y += step) {
                    if (_plan.Ground.GetBlock(point + new Vector2(x, y)) != BlockKind.Field) {
                        return true;
                    }
                }
            }

            return false;
        }

        // Заправки на въездах, кладбище за последними домами
        private void BuildOutskirts() {
            bool hasCemetery = false;
            foreach (CityStreet street in _plan.Streets.Where(s => s.Kind == StreetKind.Main).ToList()) {
                List<Vector2> points = street.Points;
                int first = points.FindIndex(IsUsed), last = points.FindLastIndex(IsUsed);
                foreach ((int edge, int sign) in new[] { (first, -1), (last, 1) }) {
                    Vector2 point = points[Mathf.Clamp(edge + sign * 10, 0, points.Count - 1)];
                    Reserve(BlockKind.Trade, null, new Vector2Int(48, 40), point, _filler.FillGasStation, false);
                    if (!hasCemetery) {
                        hasCemetery = true;
                        Reserve(BlockKind.Cemetery, "Кладбище", new Vector2Int(_random.Range(280, 360), _random.Range(230, 290)), points[Mathf.Clamp(edge + sign * 45, 0, points.Count - 1)], _filler.FillCemetery, false);
                    }
                }
            }
        }

        // Ближайшее к точке свободное место. Возвращает его середину
        private Vector2 Reserve(BlockKind kind, string name, Vector2Int size, Vector2 near, Action<RectInt> fill, bool isInRegion = true) {
            RectInt? place = _filler.FindPlace(size, near, 900f, 0, isInRegion);
            if (!place.HasValue) {
                return near;
            }

            _filler.Reserve(place.Value, kind, name);
            fill(place.Value);
            return place.Value.center;
        }

        private Vector2 GetRandomOffset(float distance) {
            float angle = _random.Range(0f, 6.28f);
            return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance;
        }

        // Улица целиком либо центральная, либо нет: в соседних клетках карты она одинаковая
        private void FindCentralStreets() {
            const float step = 10f, aside = 12f, most = 0.5f;
            foreach (CityStreet street in _plan.Streets.Where(s => !s.IsRural)) {
                CityWalk walk = new(street.Points);
                int count = 0, central = 0;
                for (float along = 0f; along < walk.Length; along += step) {
                    (Vector2 point, Vector2 direction) = walk.GetPoint(along);
                    foreach (int side in new[] { -1, 1 }) {
                        BlockKind block = _plan.Ground.GetBlock(point + Vector2.Perpendicular(direction) * (side * (street.Width / 2f + aside)));
                        count++;
                        central += block is BlockKind.OldCenter or BlockKind.Square or BlockKind.Trade ? 1 : 0;
                    }
                }

                street.IsCentral = central > count * most;
            }
        }

        private void NameStreets() {
            List<string> names = CityNames.Streets.ToList();
            _plan.Streets[0].Name = "Советская";
            _plan.Streets[1].Name = "Ленина";
            foreach (CityStreet street in _plan.Streets.Skip(2).Where(s => s.Kind != StreetKind.Driveway).OrderBy(s => s.Kind).ThenByDescending(s => CityCurve.GetLength(s.Points))) {
                if (names.Count == 0) {
                    return;
                }

                street.Name = _random.Pick(names);
                names.Remove(street.Name);
            }
        }
    }
}
