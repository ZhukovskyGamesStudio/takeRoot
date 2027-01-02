using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    // Превращает клетку города в план района: дома стоят там же, где на карте города, но уже с комнатами и участками
    public class DistrictGenerator {
        // Ширина колонны стоянки: два ряда машин и проезд
        private const int LotColumn = 34;

        // Метров за границей клетки, в пределах которых дороги ещё нужны: въезды к соседям те же, что у них самих
        private const int RoadMargin = 32;

        private const int Tiles = CityCells.TilesPerMeter;

        // Пока не прошли все стили, ни один не повторяется
        private const int StylesInTurn = 6, LowRiseStyles = 3, ShedStyles = 2, TallStyles = 8, ApartmentStyles = 9;

        // Кирпич без отделки нарисован только для первого этажа
        private const int BrickStyle = 0;

        // Дом чуть сдвигается, если на месте с карты он не помещается
        private const int MaxShift = 8, MaxShedShift = 12, PlansPerHouse = 4;
        private const int MapEdge = 3;

        private const int SideGap = 5, ApartmentsSideGap = 4, FrontGap = 7, ApartmentsFrontGap = 5;

        private const int ShopMargin = 8, TrashAside = 3, TrashBelow = 7;
        private const int PathWidth = 4, MaxPathLength = 60;
        private const float PavedPath = 1.6f;

        // Ворота открываются прямо на общий проезд
        private const int GaragesFrontGap = 2;

        // От боковой стены до асфальта или тротуара
        private const int RoadGap = 3;
        private const float PoleDistance = 56f, LampDistance = 44f, TallLampDistance = 55f;

        private readonly Random _random;
        private readonly HouseGenerator _houses;
        private readonly ApartmentHouseGenerator _apartments;
        private readonly UtilityBuildingGenerator _utility;
        private readonly SchoolGenerator _schools;
        private readonly KindergartenGenerator _kindergartens;
        private readonly CityPlan _city;
        private readonly RectInt _cityArea;
        private readonly Vector2Int _cell;
        private readonly int _seed;

        // Какой дорогой клетки стала улица города
        private readonly Dictionary<CityStreet, RoadLine> _streets = new();
        private DistrictPlan _plan;

        public DistrictGenerator(CityPlan city, Vector2Int cell, int seed) {
            _random = new Random(seed);
            _houses = new HouseGenerator(_random);
            _apartments = new ApartmentHouseGenerator(_random);
            _utility = new UtilityBuildingGenerator(_random);
            _schools = new SchoolGenerator(_random);
            _kindergartens = new KindergartenGenerator(_random);
            _city = city;
            _cell = cell;
            _seed = seed;
            _cityArea = CityCells.GetArea(cell);
        }

        // Встанет ли в клетке хоть один дом с подъездами: рядом с улицами и школой место на карте бывает теснее, чем нужно настоящему дому
        public static bool HasApartments(CityPlan city, Vector2Int cell) {
            DistrictGenerator generator = new(city, cell, 0);
            generator._plan = new DistrictPlan { Area = new RectInt(Vector2Int.zero, generator._cityArea.size * Tiles) };
            generator.AddRoads();
            generator.AddPublics(new CourtyardPlanner(generator._random, generator._plan));
            generator.AddAllApartments();
            return generator._plan.Houses.Any(h => h.Plan.IsApartments);
        }

        public DistrictPlan Generate() {
            _plan = new DistrictPlan { Area = new RectInt(Vector2Int.zero, _cityArea.size * Tiles) };
            AddRoads();
            CourtyardPlanner courtyards = new(_random, _plan);
            AddPublics(courtyards);
            AddAllApartments();

            foreach (CityBuilding building in _city.Buildings.Where(b => b.Kind == BuildingKind.PrivateHouse && b.Area.Overlaps(_cityArea)).OrderBy(b => b.Area.y).ThenBy(b => b.Area.x)) {
                AddHouse(building);
            }

            foreach (CityBuilding building in _city.Buildings.Where(b => (b.Kind == BuildingKind.Shop || CityCells.IsSupermarket(b)) && _cityArea.Contains(Vector2Int.FloorToInt(b.Area.center)))) {
                AddShop(building);
            }

            // Самая долгая часть дома. Ни случайности, ни соседей ей не нужно, поэтому дома считаются сразу все.
            // Дворы планируются позже: кусты не должны закрывать щиты на фасадах
            Parallel.ForEach(_plan.Houses.Where(h => !h.Plan.IsUtility), h => HouseNetworksPlanner.PlanAll(h.Plan));
            NumberHouses();
            ChooseStyles();
            ChooseApartmentStyles();
            if (_plan.Houses.Any(h => h.Plan.IsLowRise)) {
                ChooseLowRiseStyles();
            }

            NetworkBuildings networkBuildings = new(_plan, _seed);
            networkBuildings.PlaceAll(_city, _cityArea);
            List<PlacedHouse> apartments = _plan.Houses.Where(h => h.Plan.IsApartments).ToList();
            foreach (PlacedHouse house in apartments.Where(h => !IsAtStreet(h))) {
                foreach (RoadLine drive in courtyards.AddDrive(house)) {
                    _plan.Roads.Add(drive);
                    AddRoadCells(drive);
                }
            }

            foreach (CityBuilding building in _city.Buildings.Where(b => b.Kind is BuildingKind.Garage or BuildingKind.Transformer && b.Area.Overlaps(_cityArea))) {
                AddUtility(building, courtyards);
            }

            foreach (CityBuilding building in _city.Buildings.Where(b => b.Kind == BuildingKind.Parking && Contains(_cityArea, b.Area))) {
                AddParking(building);
            }

            RectInt around = new(_cityArea.min - Vector2Int.one * RoadMargin, _cityArea.size + 2 * RoadMargin * Vector2Int.one);
            foreach (CityBuilding building in _city.Buildings.Where(b => b.Kind == BuildingKind.Parking && !b.Area.Overlaps(_cityArea) && b.Area.Overlaps(around))) {
                AddForeignLotEntry(building);
            }

            foreach (PlacedHouse house in _plan.Houses.Where(h => !h.Plan.IsUtility || h.Plan.IsShop)) {
                AddPaths(house);
                foreach (PassagePlan door in house.Plan.Passages.Where(p => p.IsToShop && !p.IsMirrored && p.Outside == Side.South)) {
                    // У двойных дверей вторая створка справа
                    AddPorchThings(house, house.Plan.IsSupermarket ? new RectInt(door.Area.position, new Vector2Int(2 * door.Area.width, 1)) : door.Area);
                }
            }

            foreach (PlacedHouse market in _plan.Houses.Where(h => h.Plan.IsSupermarket)) {
                AddMarketWay(market);
            }

            ParkingPlanner parking = new(_plan, _seed ^ 0x51ab);
            parking.PlanDrives();
            new FootwayPlanner(_plan, _city.Buildings.Where(b => b.Area.Overlaps(around)).Select(GetDrawn).ToList()).PlanAll();
            new ZebraPlanner(_plan).PlanAll();
            ApronPlanner aprons = new(_plan);
            aprons.PlanAll();
            AddRoadside();
            parking.PlanStreets();
            AddGreens();
            new RuralWalkPlanner(_plan).PlanAll();
            new PlotPlanner(_plan).Divide();
            aprons.PlanPrivate();
            // Сарай ставят, когда участки уже поделены: на границе ему не место
            foreach (CityBuilding building in _city.Buildings.Where(b => b.Kind == BuildingKind.Shed && b.Area.Overlaps(_cityArea))) {
                AddUtility(building, courtyards);
            }

            PublicGroundPlanner grounds = new(_random, _plan);
            foreach (PlacedHouse house in _plan.Houses.Where(h => h.Plan.IsPublic)) {
                foreach (PassagePlan door in house.Plan.Passages.Where(p => p.IsEntrance)) {
                    AddPorchThings(house, door.Area);
                }

                if (grounds.Plan(house) is { } track) {
                    AddRoad(track);
                }

                grounds.AddFence(house);
            }

            new YardPlanner(_random, _plan).PlanAll();
            GatePlanner gates = new(_plan);
            gates.OpenAll();
            gates.CutDetours();
            parking.AddCars();
            foreach (PlacedHouse house in apartments) {
                courtyards.AddPlayground(house);
            }

            // В частном секторе площадка одна на всех, на незастроенном участке
            if (_plan.Houses.Where(h => h.Plan.IsPrivate).OrderBy(h => ((Vector2)h.Area.center - _plan.Area.center).sqrMagnitude).FirstOrDefault() is { } middle && apartments.Count == 0) {
                courtyards.AddPlayground(middle);
            }

            new CommonGroundPlanner(_random, _plan).PlanAll();

            AddAlongRoads(FurnitureType.PowerPole, PoleDistance, 1, r => PowerLinePlanner.HasPoles(_plan, r));
            AddAlongRoads(FurnitureType.Lamppost, LampDistance, -1, r => r.HasSidewalks);
            // Навес контейнеров высокий: у гаражей, будок и стоянок он налезал бы на крышу и на машины, поэтому на это время место вокруг них занято
            List<RectInt> besideRoofs = _plan.Houses.Where(h => h.Plan.IsUtility).Select(h => h.Drawn).Concat(_plan.Lots).Select(r => new RectInt(r.xMin - TrashAside, r.yMin - TrashBelow, r.width + 2 * TrashAside, r.height + TrashBelow + TrashAside)).ToList();
            int gardens = _plan.Gardens.Count;
            _plan.Gardens.AddRange(besideRoofs);
            AddGarbage();
            _plan.Gardens.RemoveRange(gardens, besideRoofs.Count);
            AddYardLamps();
            new CenterPavingPlanner(_plan).PlanAll();
            new LawnPlanner(_plan, IsWild).PlanAll();
            new BackyardPlanner(_plan, _seed).PlanAll();
            new TreePlanner(_random, _plan, IsWild).PlanAll();
            _plan.RemoveObjects(IsCutByEdge);
            _plan.RemoveObjects(IsPoleBehindRoof);
            PowerLinePlanner wires = new(_plan);
            wires.ConnectAll(PoleDistance);
            new NetworkPlanner(_plan, _city, _cell, networkBuildings, _streets, wires).PlanAll();
            Vector2 center = _plan.Area.center;
            _plan.StartHouse = _plan.Houses.Where(h => h.Plan.IsPrivate || h.Plan.IsApartments).OrderBy(h => (h.Area.center - center).sqrMagnitude).First();
            return _plan;
        }

        private void AddPublics(CourtyardPlanner courtyards) {
            foreach (CityBuilding building in _city.Buildings.Where(b => CityCells.IsPublic(b) && b.Area.Overlaps(_cityArea))) {
                AddPublic(building, courtyards);
            }
        }

        private void AddAllApartments() {
            foreach (CityBuilding building in _city.Buildings.Where(b => CityCells.IsApartments(b) && b.Area.Overlaps(_cityArea)).OrderBy(CityCells.IsEndOn)) {
                AddApartments(building);
            }
        }

        // Вокруг нет ни квартала, ни отведённого участка: край города, берег, поле
        private bool IsWild(Vector2Int cell) {
            const float reach = 24f;
            Vector2 point = (Vector2)cell / Tiles + _cityArea.min;
            return new[] { Vector2.zero, Vector2.up, Vector2.down, Vector2.left, Vector2.right }.All(s => _city.Ground.GetBlock(point + s * reach) == BlockKind.Field);
        }

        private Vector2 ToTiles(Vector2 point) => (point - _cityArea.min) * Tiles;

        private void AddRoads() {
            RectInt near = new(_cityArea.min - Vector2Int.one * RoadMargin, _cityArea.size + 2 * RoadMargin * Vector2Int.one);
            foreach (CityStreet street in _city.Streets) {
                if (!IsNear(street.Points, near)) {
                    continue;
                }

                RoadLine road = new() {
                    Points = CutToArea(street.Points.Select(ToTiles).ToList()), Name = street.Name, HasSidewalks = !street.IsRural, IsRough = street.IsRural && !street.IsDirt, HasMarking = street.Kind <= StreetKind.Local && !street.IsRural,
                    Width = street.Kind switch { StreetKind.Main => 18f, StreetKind.District => 14f, StreetKind.Local => street.IsRural ? 11f : 12f, _ => 8f }
                };
                // Между бордюром и тротуаром газон под ряд деревьев, а между дворами места мало: тротуар сразу за бордюром
                (road.Lawn, road.Sidewalk) = street.Kind switch { StreetKind.Main => (8f, 4f), StreetKind.District => (6.5f, 4f), StreetKind.Local => (4.5f, 3.5f), _ => (0.5f, 3f) };
                if (road.HasSidewalks && street.IsCentral) {
                    // В старом центре газона у дороги нет, от бордюра до домов всё замощено
                    const float lawn = 0.5f;
                    (road.Lawn, road.Sidewalk, road.IsCentral) = (lawn, road.Sidewalk + road.Lawn - lawn, true);
                }

                // Чётность начала улицы случайна, но одна и та же для всех клеток
                road.WalkSide = Mathf.RoundToInt(street.Points[0].x) % 2 == 0 ? 1 : -1;
                _plan.Roads.Add(road);
                _streets[street] = road;
            }

            foreach (CityDrive drive in _city.Drives.Where(d => IsNear(d.Points, near))) {
                _plan.Roads.Add(new RoadLine { Points = drive.Points.Select(ToTiles).ToList(), Width = CourtyardPlanner.DriveWidth, IsDrive = true, IsCourt = true });
            }

            foreach (RoadLine road in _plan.Roads) {
                if (!road.HasMarking && !road.IsCourt) {
                    EndAtPavedRoad(road);
                    road.Points.Reverse();
                    EndAtPavedRoad(road);
                    road.Points.Reverse();
                }

                AddRoadCells(road);
            }
        }

        // Улица тянется через весь город, а нужен только кусок у этой клетки
        private List<Vector2> CutToArea(List<Vector2> points) {
            const int margin = 80;
            RectInt area = new(_plan.Area.position - Vector2Int.one * margin, _plan.Area.size + Vector2Int.one * (2 * margin));
            int first = points.FindIndex(p => area.Contains(Vector2Int.FloorToInt(p))), last = points.FindLastIndex(p => area.Contains(Vector2Int.FloorToInt(p)));
            if (first < 0) {
                return points;
            }

            first = Mathf.Max(0, first - 1);
            return points.GetRange(first, Mathf.Min(points.Count - 1, last + 1) - first + 1);
        }

        private static bool IsNear(List<Vector2> points, RectInt area) {
            (Vector2 min, Vector2 max) = CityCurve.GetBounds(points);
            return min.x <= area.xMax && max.x >= area.xMin && min.y <= area.yMax && max.y >= area.yMin;
        }

        // Проезд, который на карте чуть проскочил улицу, кончается на её середине, а не тупиком на той стороне
        private void EndAtPavedRoad(RoadLine road) {
            const float maxOvershoot = 6f;
            float length = CityCurve.GetLength(road.Points);
            foreach (RoadLine paved in _plan.Roads.Where(r => r != road && r.IsPaved && !r.IsCourt)) {
                float tail = paved.Reach + maxOvershoot;
                if (length < tail * 2f || CityCurve.GetNearest(paved.Points, road.Points[^1]).distance > tail) {
                    continue;
                }

                for (float back = 1f; back < tail * 2f; back++) {
                    Vector2 point = CityCurve.GetPoint(road.Points, length - back).point;
                    if (CityCurve.GetNearest(paved.Points, point).distance > 1f) {
                        continue;
                    }

                    float along = 0f;
                    int kept = 1;
                    while (kept < road.Points.Count && along + Vector2.Distance(road.Points[kept - 1], road.Points[kept]) < length - back) {
                        along += Vector2.Distance(road.Points[kept - 1], road.Points[kept]);
                        kept++;
                    }

                    road.Points.RemoveRange(kept, road.Points.Count - kept);
                    road.Points.Add(point);
                    return;
                }
            }
        }

        private void AddRoadCells(RoadLine road) {
            // Запас на то, что клетка больше точки
            float reach = road.Reach + 0.7f;
            if (road.IsDrive) {
                // У проезда прямые торцы, их углы дальше от середины
                Vector2 corner = Vector2.one * (road.Width / 2f + 1f);
                foreach (Vector2 end in new[] { road.Points[0], road.Points[^1] }) {
                    RectInt square = new() { min = Vector2Int.CeilToInt(end - corner), max = Vector2Int.FloorToInt(end + corner) + Vector2Int.one };
                    // ClampToBounds перенёс бы на край клетки торец, который целиком за ней
                    _plan.RoadCells.UnionWith(square.GetCells().Where(_plan.Area.Contains));
                }
            }

            for (int i = 1; i < road.Points.Count; i++) {
                Vector2 from = road.Points[i - 1], along = road.Points[i] - from;
                Vector2 min = Vector2.Min(from, from + along) - Vector2.one * reach, max = Vector2.Max(from, from + along) + Vector2.one * reach;
                RectInt cells = new() { min = Vector2Int.FloorToInt(min), max = Vector2Int.CeilToInt(max) };
                cells.ClampToBounds(_plan.Area);
                foreach (Vector2Int cell in cells.GetCells()) {
                    float part = Mathf.Clamp01(Vector2.Dot(cell - from, along) / Mathf.Max(along.sqrMagnitude, 0.01f));
                    if ((from + along * part - cell).sqrMagnitude < reach * reach) {
                        _plan.RoadCells.Add(cell);
                    }
                }
            }
        }

        private (RoadLine road, Vector2 point) FindRoad(Vector2 from) {
            RoadLine best = null;
            Vector2 bestPoint = default;
            float bestDistance = float.MaxValue;
            foreach (RoadLine road in _plan.Roads.Where(r => !r.IsCourt)) {
                (float distance, float along) = CityCurve.GetNearest(road.Points, from);
                if (distance < bestDistance) {
                    bestDistance = distance;
                    best = road;
                    bestPoint = CityCurve.GetPoint(road.Points, along).point;
                }
            }

            return (best, bestPoint);
        }

        // Улица или общий проезд у самых подъездов: второй рядом с ней не нужен, хватает дорожек
        private bool IsAtStreet(PlacedHouse house) {
            const int near = 24, far = 34;
            int distance = house.Plan.Passages.Count(p => p.IsEntrance && !p.IsToShop) > 1 ? near : far;
            Vector2 from, to;
            if (house.Plan.IsEndOn) {
                int x = house.Plan.Entrances == Side.West ? house.AreaWithPorches.xMin - distance : house.AreaWithPorches.xMax + distance;
                (from, to) = (new Vector2(x, house.Area.yMin), new Vector2(x, house.Area.yMax));
            } else {
                (from, to) = (new Vector2(house.Area.xMin, house.Area.yMin - distance), new Vector2(house.Area.xMax, house.Area.yMin - distance));
            }

            Vector2 wall = house.Plan.IsEndOn ? new Vector2(house.Plan.Entrances == Side.West ? house.AreaWithPorches.xMin : house.AreaWithPorches.xMax, house.Area.center.y) : new Vector2(house.Area.center.x, house.Area.yMin);
            return _plan.Roads.Any(r => r.IsPaved && !r.IsPocket && new[] { from, (from + to) / 2f, to }.All(p => {
                (float toStreet, float along) = CityCurve.GetNearest(r.Points, p);
                Vector2 point = CityCurve.GetPoint(r.Points, along).point, outside = (from + to) / 2f - wall;
                return toStreet < distance && Vector2.Dot(point - wall, outside) > 0f && Mathf.Abs(Vector2.Dot(point - wall, outside.normalized)) < distance;
            }));
        }

        private void AddHouse(CityBuilding building) {
            RectInt place = new(Vector2Int.RoundToInt(ToTiles(building.Area.min)), building.Area.size * Tiles);
            (RoadLine road, Vector2 nearest) = FindRoad(place.center);
            Vector2 toRoad = nearest - place.center;
            Side street = Mathf.Abs(toRoad.y) >= Mathf.Abs(toRoad.x) ? toRoad.y < 0f ? Side.South : Side.North : toRoad.x < 0f ? Side.West : Side.East;
            for (int i = 0; i < PlansPerHouse; i++) {
                HousePlan plan = _houses.Generate(PickScheme(street, building.Storeys > 1), street == Side.North);
                Vector2Int position = new(Mathf.RoundToInt(place.center.x - plan.Size.x / 2f), street == Side.North ? place.yMax - plan.Size.y : place.yMin);
                PlacedHouse house = new() { Plan = plan, Position = position + GetSetback(street), Street = street, StreetName = road?.Name, HasCanopy = _random.Chance(0.5f) };
                if (TryFit(house)) {
                    _plan.AddHouse(house);
                    return;
                }
            }
        }

        // Каждый строился сам: кто ближе к улице, кто глубже на участке
        private Vector2Int GetSetback(Side street) {
            const int deepest = 7, aside = 2;
            int deep = _random.Range(0, deepest), shift = _random.Range(-aside, aside);
            return street switch { Side.South => new Vector2Int(shift, deep), Side.North => new Vector2Int(shift, -deep), Side.West => new Vector2Int(deep, shift), _ => new Vector2Int(-deep, shift) };
        }

        // Для съёмки: с -entrances north все дома длинной стороной к нам, кроме девятиэтажек, стоят входом назад
        private static readonly bool IsEveryEntranceBehind = System.Environment.CommandLine.Contains("-entrances north");

        // Для съёмки: с -shops outside в каждом многоквартирном доме есть магазин, и он смотрит в сторону, противоположную подъездам
        private static readonly bool IsEveryShopOutside = System.Environment.CommandLine.Contains("-shops outside");

        private static Side GetEntrances(CityBuilding building) {
            Side? asked = building.Entrances ?? (IsEveryEntranceBehind ? Side.North : null);
            return asked == Side.North && building.Storeys <= ApartmentHouseGenerator.MaxWithoutLift ? Side.North : Side.South;
        }

        private static Side GetShops(CityBuilding building, Side entrances) => building.Shops ?? (IsEveryShopOutside || building.Entrances != null || entrances == Side.North ? entrances.GetOpposite() : Side.South);

        private static bool HasShop(CityBuilding building) => building.HasShop || IsEveryShopOutside;

        private void AddApartments(CityBuilding building) {
            if (CityCells.GetApartments(building, _cell) is not { } part) {
                return;
            }

            RectInt place = new(Vector2Int.RoundToInt(ToTiles(part.min)), part.size * Tiles);
            if (CityCells.IsEndOn(building)) {
                AddEndOnApartments(building, place);
                return;
            }

            bool isLowRise = CityCells.IsLowRise(building);
            Side entrances = GetEntrances(building);
            for (int sections = CityCells.CountSections(building, part); sections > 0; sections--) {
                HousePlan plan = _apartments.Generate(sections, building.Storeys, entrances, isLowRise, HasShop(building), GetShops(building, entrances));
                // Башню у самого края клетки укоротить нельзя, она чуть отодвигается от него
                int left = Mathf.Clamp(Mathf.RoundToInt(place.center.x - plan.Size.x / 2f), MapEdge, _plan.Area.xMax - MapEdge - plan.Size.x);
                PlacedHouse house = new() { Plan = plan, Position = new Vector2Int(left, place.yMin), StyleNumber = building.Style, Street = entrances, StreetName = FindRoad(place.center).road?.Name };
                if (TryFit(house)) {
                    _plan.AddHouse(house);
                    return;
                }
            }

            Debug.LogWarning($"No place for apartments at {place}");
        }

        // Город уже выбрал место, где здание целиком в клетке. От входа до улицы асфальт
        private void AddPublic(CityBuilding building, CourtyardPlanner courtyards) {
            Vector2Int position = Vector2Int.RoundToInt(ToTiles(building.Area.min));
            PlacedHouse house = new() { Plan = building.Kind == BuildingKind.School ? _schools.Generate() : _kindergartens.Generate(), Position = position, Street = Side.South, StreetName = FindRoad(ToTiles(building.Area.center)).road?.Name };
            if (!TryFit(house)) {
                Debug.LogWarning($"No place for {building.Name} at {position}");
                return;
            }

            house.Grounds = new RectInt(Vector2Int.RoundToInt(ToTiles(building.Plot.min)), building.Plot.size * Tiles);
            _plan.AddHouse(house);
            if (courtyards.FindLane(house, house.Area.yMin - PublicGroundPlanner.DriveDistance) is { } drive) {
                RoadLine road = new() { Points = drive, Width = CourtyardPlanner.DriveWidth, IsDrive = true, Name = house.StreetName };
                _plan.Roads.Add(road);
                AddRoadCells(road);
                if (house.Plan.IsSchool) {
                    foreach (RoadLine row in PublicGroundPlanner.CreateSquare(house)) {
                        _plan.Roads.Add(row);
                        AddRoadCells(row);
                    }
                }
            }
        }

        private static bool Contains(RectInt area, RectInt inner) => inner.xMin >= area.xMin && inner.xMax <= area.xMax && inner.yMin >= area.yMin && inner.yMax <= area.yMax;

        // Машины по обе стороны от проезда, выезд вверх или вниз до ближайшей дороги
        // Въезд на чужую стоянку сразу за границей клетки: сама она там, а дорога к ней здесь
        private void AddForeignLotEntry(CityBuilding building) {
            RectInt lot = new(Vector2Int.RoundToInt(ToTiles(building.Area.min)), building.Area.size * Tiles);
            if (FindLotEntry(lot) is { } entry && (_plan.Area.Contains(Vector2Int.RoundToInt(entry.to)) || _plan.Area.Contains(Vector2Int.RoundToInt(entry.to - (entry.to - entry.from).normalized * CourtyardPlanner.DriveWidth)))) {
                AddRoad(new RoadLine { Points = new List<Vector2> { entry.from, entry.to }, Width = CourtyardPlanner.DriveWidth, IsDrive = true, IsPocket = true });
            }
        }

        private static (int columns, int margin) GetLotColumns(RectInt lot) => (lot.width / LotColumn, lot.width % LotColumn / 2);

        // Самый короткий въезд от середины стоянки до асфальта. Мешают только здания города, поэтому обе соседние клетки находят один и тот же
        private (Vector2 from, Vector2 to)? FindLotEntry(RectInt lot) {
            const int maxLane = 60, aside = 4;
            (int columns, int margin) = GetLotColumns(lot);
            RectInt around = new(lot.xMin, lot.yMin - maxLane, lot.width, lot.height + 2 * maxLane);
            List<RectInt> walls = _city.Buildings.Where(b => b.Kind != BuildingKind.Parking).Select(GetDrawn).Where(around.Overlaps).ToList();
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

        // Участок школы занят целиком, у остальных мешает и нарисованный верх
        private RectInt GetDrawn(CityBuilding building) {
            RectInt area = CityCells.IsPublic(building) ? building.Plot : building.Area;
            return new RectInt(Vector2Int.RoundToInt(ToTiles(area.min)), (area.size + Vector2Int.up * CityCells.GetOverhang(building.Storeys)) * Tiles);
        }

        private void AddParking(CityBuilding building) {
            const int stall = 6, minRows = 30, aside = 4, columnWidth = LotColumn, laneMargin = 1;
            const float carChance = 0.85f;
            RectInt lot = new(Vector2Int.RoundToInt(ToTiles(building.Area.min)), building.Area.size * Tiles);
            RectInt wide = new(lot.position - Vector2Int.one * 2, lot.size + Vector2Int.one * 4);
            if (wide.GetCells().Any(c => !_plan.Area.Contains(c) || _plan.RoadCells.Contains(c)) || _plan.Houses.Any(h => h.Drawn.Overlaps(wide) || h.Grounds.Overlaps(wide))) {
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
            AddRoad(new RoadLine { Points = new List<Vector2> { from, to }, Width = CourtyardPlanner.DriveWidth, IsDrive = true, IsPocket = true });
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

        // Воротами и дверью всегда к нам. Перед гаражами асфальт
        // Дом сарая бывает в соседней клетке: здесь такой стоял бы один посреди деревьев
        private bool HasOwner(PlacedHouse shed) {
            const int toApartments = 60;
            Vector2Int place = shed.Position;
            return _plan.Houses.Any(h => h.Plan.IsPrivate ? h.Plot.Contains(place) && h.Plot.Contains(shed.Area.max - Vector2Int.one) : h.Plan.IsApartments && (h.Area.center - place).magnitude < toApartments);
        }

        private void AddUtility(CityBuilding building, CourtyardPlanner courtyards) {
            const float yardWidth = 5.4f, yardDistance = 3.2f, laneWidth = 6f;
            const int laneDistance = 5;
            Vector2Int min = Vector2Int.Max(building.Area.min, _cityArea.min), max = Vector2Int.Min(building.Area.max, _cityArea.max);
            RectInt place = new(Vector2Int.RoundToInt(ToTiles(min)), (max - min) * Tiles);
            bool isGarages = building.Kind == BuildingKind.Garage, isSheds = building.Kind == BuildingKind.Shed;
            for (int count = isGarages ? UtilityBuildingGenerator.CountGarages(place.width - 2 * MapEdge) : isSheds ? UtilityBuildingGenerator.CountSheds(place.width) : 1; count > 0; count--) {
                HousePlan plan = isGarages ? _utility.GenerateGarages(count) : isSheds ? _utility.GenerateSheds(count) : _utility.GenerateTransformer();
                PlacedHouse house = new() { Plan = plan, Position = new Vector2Int(Mathf.RoundToInt(place.center.x - plan.Size.x / 2f), place.yMin), Street = Side.South, StyleNumber = _random.Range(0, ShedStyles - 1) };
                if (!TryFit(house)) {
                    continue;
                }

                if (isSheds && !HasOwner(house)) {
                    return;
                }

                // Гараж, к которому не подъехать, никому не нужен. Перед длинным рядом город уже провёл общий проезд
                RectInt front = new(house.Area.xMin, house.Area.yMin - laneDistance - 2, house.Area.width, 1);
                bool isAtDrive = isGarages && front.GetCells().Count(_plan.RoadCells.Contains) > front.width / 2;
                List<Vector2> lane = isGarages && !isAtDrive ? courtyards.FindLane(house, house.Area.yMin - laneDistance) : null;
                if (isGarages && !isAtDrive && lane == null && !new RectInt(house.Area.xMin, house.Area.yMin - 2 * laneDistance, house.Area.width, 2 * laneDistance).GetCells().Any(_plan.RoadCells.Contains)) {
                    continue;
                }

                house.Plot = house.Area;
                _plan.AddHouse(house);
                foreach (RectInt door in plan.Passages.Where(p => p.IsEntrance).Select(p => p.Area)) {
                    // Подход к двери остаётся свободным, на чужом участке тоже
                    const int approach = 3;
                    _plan.Paths.UnionWith(new RectInt(house.Position.x + door.xMin, house.Position.y + door.yMin - approach, door.width, approach).GetCells().Where(_plan.Area.Contains));
                }

                if (isGarages) {
                    float y = house.Area.yMin - yardDistance;
                    AddRoad(new RoadLine { Points = new List<Vector2> { new(house.Area.xMin + 2, y), new(house.Area.xMax - 3, y) }, Width = yardWidth, IsRough = true, IsYard = true });
                    if (lane != null) {
                        AddRoad(new RoadLine { Points = lane, Width = laneWidth, IsRough = true, IsLane = true });
                    }
                }

                return;
            }
        }

        private void AddRoad(RoadLine road) {
            _plan.Roads.Add(road);
            AddRoadCells(road);
        }

        // Подъезды с той длинной стороны, где есть место для двора
        private void AddEndOnApartments(CityBuilding building, RectInt place) {
            // У края клетки длинному дому бывает некуда отодвинуться от соседа: тогда он на секцию короче
            // Не вышло и так — между улицей и проездом тесно, и от стены до них остаётся одна отмостка
            foreach (int roadGap in new[] { RoadGap, ApronPlan.Depth }) {
                for (int sections = place.height / ApartmentSection.Length; sections > 0; sections--) {
                    if (TryAddEndOnApartments(building, place, sections, roadGap)) {
                        return;
                    }
                }
            }

            Debug.LogWarning($"No place for end-on apartments at {place}");
        }

        private bool TryAddEndOnApartments(CityBuilding building, RectInt place, int sections, int roadGap) {
            const int yardWidth = 36;
            int length = ApartmentSection.GetLength(sections);
            // Дом, начало которого в соседней клетке, доходит до своего настоящего дальнего конца
            int y = building.Area.yMin < _cityArea.yMin ? place.yMax - length : place.yMin;
            // Дом у самого края клетки чуть отодвигается от него вместе с крыльцом
            const int edge = MapEdge + EndOnApartmentSection.PorchStrip;
            int left = Mathf.Clamp(Mathf.RoundToInt(place.center.x - ApartmentSection.Depth / 2f), edge, _plan.Area.xMax - edge - ApartmentSection.Depth);
            RectInt west = new(left - yardWidth, y, yardWidth, length), east = new(left + ApartmentSection.Depth, y, yardWidth, length);
            int CountTaken(RectInt yard) => yard.GetCells().Count(c => !_plan.Area.Contains(c) || _plan.RoadCells.Contains(c) || _plan.Houses.Any(h => h.Drawn.Contains(c)));
            bool isLowRise = CityCells.IsLowRise(building);
            Side[] sides = (building.Entrances ?? building.Yard) is { } inner ? new[] { inner } : CountTaken(west) < CountTaken(east) ? new[] { Side.West, Side.East } : new[] { Side.East, Side.West };
            foreach (Side side in sides) {
                PlacedHouse house = new() { Plan = _apartments.Generate(sections, building.Storeys, side, isLowRise, HasShop(building), GetShops(building, side)), StyleNumber = building.Style, Street = side, StreetName = FindRoad(place.center).road?.Name };
                // Дом короче настоящего, поэтому может стоять у любого из его концов
                foreach (int start in new[] { y, place.yMin, place.yMax - length }.Distinct()) {
                    house.Position = new Vector2Int(left, start);
                    if (TryFit(house, roadGap)) {
                        _plan.AddHouse(house);
                        return true;
                    }
                }
            }

            return false;
        }

        // Соседние дома не повторяют схему друг друга
        private HouseScheme PickScheme(Side street, bool isTall) {
            if (isTall && street != Side.North) {
                return HouseScheme.TwoStoreys;
            }

            HouseScheme? previous = _plan.Houses.LastOrDefault()?.Plan.Scheme;
            return _random.Pick(new[] { HouseScheme.OneBedroom, HouseScheme.TwoBedrooms, HouseScheme.CentralCorridor }.Where(s => s != previous).ToList());
        }

        private bool TryFit(PlacedHouse house, int roadGap = RoadGap) {
            Vector2Int start = house.Position;
            int reach = house.Plan.IsSheds ? MaxShedShift : MaxShift;
            foreach (Vector2Int shift in new RectInt(-reach, -reach, reach * 2 + 1, reach * 2 + 1).GetCells().OrderBy(s => s.sqrMagnitude)) {
                house.Position = start + shift;
                if (IsPlaceFree(house, roadGap) && (!house.Plan.IsSheds || IsShedPlaceFree(house))) {
                    return true;
                }
            }

            return false;
        }

        // Целиком на одном участке, в стороне от изгороди и заборов, или целиком на ничьей земле
        private bool IsShedPlaceFree(PlacedHouse house) {
            const int approach = 4, toHedge = 3, toFence = 2;
            RectInt area = new(house.Area.xMin - toHedge, house.Area.yMin - approach, house.Area.width + 2 * toHedge, house.Area.height + approach + toFence);
            bool isInside = _plan.Houses.Where(h => h.Plan.IsPrivate && h.Plot.Overlaps(area)).All(h => area.xMin >= h.Plot.xMin && area.xMax <= h.Plot.xMax && area.yMin >= h.Plot.yMin && area.yMax <= h.Plot.yMax);
            return isInside && !_plan.IsTouchingPavilion(house.Drawn) && _plan.IsFree(new RectInt(house.Area.xMin, house.Area.yMin - approach, house.Area.width, house.Area.height + approach));
        }

        private bool IsPlaceFree(PlacedHouse house, int roadGap) {
            RectInt area = house.AreaWithPorches, drawn = house.Drawn;
            if (area.xMin < MapEdge || area.xMax > _plan.Area.xMax - MapEdge || area.yMin < MapEdge || drawn.yMax > _plan.Area.yMax) {
                return false;
            }

            if (_plan.Houses.Any(h => h.Grounds.Overlaps(area))) {
                return false;
            }

            int side = house.Plan.IsApartments ? ApartmentsSideGap : SideGap;
            RectInt wide = new(area.xMin - side, area.yMin - FrontGap, area.width + 2 * side, area.height + FrontGap);
            // Верхние этажи нарисованы выше дома, а крыльцо сбоку остаётся внизу
            RectInt roof = new(house.Area.xMin - side, area.yMax, house.Area.width + 2 * side, drawn.yMax - area.yMax);
            if (_plan.Houses.Any(h => wide.Overlaps(h.AreaWithPorches) || roof.Overlaps(h.AreaWithPorches) || new RectInt(area.xMin - side, area.yMin - 2, area.width + 2 * side, area.height).Overlaps(h.Drawn))) {
                return false;
            }

            // Высокий дом закрывает собой проезд за ним, как и настоящий
            int top = house.Plan.IsApartments || house.Plan.IsPublic ? area.yMax : drawn.yMax, front = house.Plan.IsApartments ? ApartmentsFrontGap : house.Plan.Scheme == HouseScheme.Garages ? GaragesFrontGap : FrontGap;
            RectInt yard = new(area.xMin - roadGap, area.yMin - front, area.width + 2 * roadGap, top - area.yMin + front);
            return !yard.GetCells().Any(_plan.RoadCells.Contains);
        }

        // По порядку вдоль улицы, на одной стороне нечётные, на другой чётные. Таблички есть только нечётные, поэтому они у домов, которые видно спереди
        private void NumberHouses() {
            foreach (IGrouping<string, PlacedHouse> street in _plan.Houses.GroupBy(h => h.StreetName ?? "")) {
                int odd = 1, even = 2;
                foreach (PlacedHouse house in street.OrderBy(h => h.Position.x + h.Position.y * 0.1f)) {
                    ref int number = ref house.IsStreetOnNorth && !house.Plan.IsApartments ? ref even : ref odd;
                    house.Number = number;
                    number += 2;
                }
            }
        }

        private void ChooseStyles() {
            List<int> left = new();
            int previous = -1;
            foreach (PlacedHouse house in _plan.Houses.Where(h => h.Plan.IsPrivate)) {
                bool IsSuitable(int style) => style != previous && (style != BrickStyle || house.Plan.Upper == null);
                if (!left.Any(IsSuitable)) {
                    left.AddRange(Enumerable.Range(0, StylesInTurn));
                }

                List<int> suitable = left.Where(IsSuitable).ToList();

                house.StyleNumber = _random.Pick(suitable);
                left.Remove(house.StyleNumber);
                previous = house.StyleNumber;
            }
        }

        // Соседние малоэтажки отделаны по-разному
        private void ChooseLowRiseStyles() {
            int style = _random.Range(0, LowRiseStyles - 1);
            foreach (PlacedHouse house in _plan.Houses.Where(h => h.Plan.IsLowRise)) {
                style = (style + _random.Range(1, LowRiseStyles - 1)) % LowRiseStyles;
                house.StyleNumber = style;
            }
        }

        // Двор задаёт первый стиль, а дом рядом с таким же берёт следующий: в списке соседние стили из одной серии
        private void ChooseApartmentStyles() {
            const int near = 160;
            List<PlacedHouse> ready = new();
            foreach (PlacedHouse house in _plan.Houses.Where(h => h.Plan.IsApartments && !h.Plan.IsLowRise)) {
                int styles = house.Plan.IsTall ? TallStyles : ApartmentStyles;
                RectInt around = new(house.Area.position - Vector2Int.one * near, house.Area.size + Vector2Int.one * (near * 2));
                List<int> taken = ready.Where(h => h.Plan.IsTall == house.Plan.IsTall && h.Area.Overlaps(around)).Select(h => h.StyleNumber).ToList();
                house.StyleNumber %= styles;
                for (int i = 0; i < styles && taken.Contains(house.StyleNumber); i++) {
                    house.StyleNumber = (house.StyleNumber + 1) % styles;
                }

                ready.Add(house);
            }
        }

        // Вывеской всегда к нам. Если улица позади, дорожка огибает магазин
        private void AddShop(CityBuilding building) {
            RectInt place = new(Vector2Int.RoundToInt(ToTiles(building.Area.min)), building.Area.size * Tiles);
            HousePlan plan = CityCells.IsSupermarket(building) ? _utility.GenerateSupermarket() : _utility.GenerateShop();
            (RoadLine road, Vector2 nearest) = FindRoad(place.center);
            Vector2 toRoad = nearest - place.center;
            Side street = Mathf.Abs(toRoad.y) >= Mathf.Abs(toRoad.x) ? toRoad.y < 0f ? Side.South : Side.North : toRoad.x < 0f ? Side.West : Side.East;
            PlacedHouse shop = new() { Plan = plan, Position = new Vector2Int(Mathf.RoundToInt(place.center.x - plan.Size.x / 2f), place.yMin), Street = plan.IsSupermarket ? Side.South : street, StreetName = road.Name };
            // У самого края не осталось бы места подойти к двери
            shop.Position.x = Mathf.Clamp(shop.Position.x, _plan.Area.xMin + ShopMargin, _plan.Area.xMax - plan.Size.x - ShopMargin);
            shop.Position.y = Mathf.Clamp(shop.Position.y, _plan.Area.yMin + ShopMargin, _plan.Area.yMax - plan.Size.y - ShopMargin);
            if (TryFit(shop)) {
                _plan.AddHouse(shop);
            }
        }

        // Лавка и урна у стены по сторонам крыльца
        private void AddPorchThings(PlacedHouse shop, RectInt door) {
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
                if (!cells.All(c => _plan.IsFree(c) && !IsBehindFence(shop, c))) {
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
        private void AddPaths(PlacedHouse house) {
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
        private void AddMarketWay(PlacedHouse market) {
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

        // Большой кусок на границе клеток виден в обеих
        private void AddGreens() {
            GardenPlanner gardens = new(_plan);
            foreach (CityGreen green in _city.Greens.Where(g => g.Area.Overlaps(_cityArea))) {
                RectInt area = new(Vector2Int.RoundToInt(ToTiles(green.Area.min)), green.Area.size * Tiles);
                if (green.IsGarden && gardens.Plan(area)) {
                    continue;
                }

                area.ClampToBounds(_plan.Area);
                _plan.Groves.Add(area);
            }
        }

        private void AddRoadside() {
            RoadsidePlanner roadside = new(_random, _plan);
            List<CityBuilding> near = _city.Buildings.Where(b => _cityArea.Contains(Vector2Int.FloorToInt(b.Area.center))).ToList();
            foreach (CityBuilding stop in near.Where(b => b.Kind == BuildingKind.BusStop)) {
                roadside.AddBusStop(ToTiles(stop.Area.center));
            }

            foreach (CityBuilding kiosk in near.Where(b => b.Kind == BuildingKind.Kiosk)) {
                roadside.AddKiosk(ToTiles(kiosk.Area.center));
            }

            new CrossroadPlanner(_plan).PlanAll();
            roadside.AddSigns();
            roadside.AddBarriers();
            roadside.AddPavementBins();
        }

        // Вдоль улицы у самой обочины: столбы с одной стороны, фонари с другой
        private void AddAlongRoads(FurnitureType type, float distance, int side, System.Func<RoadLine, bool> isSuitable) {
            // Столб лучше отодвинуть от обочины или поставить через дорогу, чем пропустить: без него линия обрывается
            (int, float)[] places = type == FurnitureType.PowerPole ? new[] { (side, 1.6f), (side, 2.6f), (side, 3.6f), (-side, 1.6f), (-side, 2.6f), (-side, 3.6f) } : new[] { (side, 1.6f) };
            foreach (RoadLine road in _plan.Roads.Where(isSuitable)) {
                float length = CityCurve.GetLength(road.Points);
                for (float along = _random.Range(4f, distance); along < length; along += distance) {
                    TryAddAt(road, along);
                }
            }

            void TryAddAt(RoadLine road, float along) {
                foreach ((int at, float gap) in places) {
                    for (float shift = 0f; shift < distance / 2f; shift += 2f) {
                        (Vector2 point, Vector2 direction) = CityCurve.GetPoint(road.Points, along + shift);
                        Vector2Int cell = Vector2Int.RoundToInt(point + Vector2.Perpendicular(direction) * at * (road.Reach + gap));
                        if (!IsNearBench(cell) && !IsAtPlayground(cell) && IsClearForLamp(cell) && (type != FurnitureType.PowerPole || !IsBelowDoor(cell)) && TryAdd(type, cell.x, cell.y)) {
                            return;
                        }
                    }
                }
            }
        }

        // Плафон смотрит вправо, поэтому у проезда вглубь экрана столб стоит слева. Где вдоль проезда идёт тротуар — за ним
        private void AddYardLamps() {
            foreach (RoadLine drive in _plan.Roads.Where(r => r.IsDrive && !r.IsPocket)) {
                float length = CityCurve.GetLength(drive.Points);
                for (float along = _random.Range(4f, TallLampDistance / 2f); along < length; along += TallLampDistance) {
                    TryAddYardLamp(drive, along, length);
                }
            }
        }

        private void TryAddYardLamp(RoadLine drive, float from, float length) {
            const float step = 2f, atKerb = 1.6f, behindFootway = 3.4f;
            foreach (int side in new[] { -1, 1 }) {
                for (float along = from; along < Mathf.Min(length, from + TallLampDistance / 2f); along += step) {
                    (Vector2 point, Vector2 direction) = CityCurve.GetPoint(drive.Points, along);
                    Vector2 normal = Mathf.Abs(direction.y) > Mathf.Abs(direction.x) ? new Vector2(Mathf.Abs(direction.y), -direction.x * Mathf.Sign(direction.y)) : new Vector2(-direction.y * Mathf.Sign(direction.x), Mathf.Abs(direction.x));
                    foreach (float gap in new[] { atKerb, behindFootway }) {
                        Vector2Int cell = Vector2Int.RoundToInt(point + normal * (side * (drive.Reach + gap)));
                        if (!IsNearBench(cell) && !IsAtPlayground(cell) && !IsBelowDoor(cell) && !IsBelowBench(cell) && IsClearForLamp(cell) && TryAdd(FurnitureType.TallLamp, cell.x, cell.y)) {
                            return;
                        }
                    }
                }
            }
        }

        // Столб вплотную к лавочке закрывал бы её или торчал из спинки, а перед ней перечёркивал бы дорожку
        private bool IsNearBench(Vector2Int cell) {
            const int distance = 3, front = 10;
            return _plan.Objects.Where(o => o.Type == FurnitureType.Bench).Select(o => o.Footprint)
                .Any(b => cell.x >= b.xMin - distance && cell.x < b.xMax + distance && cell.y >= b.yMin - front && cell.y < b.yMax + distance);
        }

        private bool IsBelowBench(Vector2Int cell) {
            const int height = 17;
            return _plan.Objects.Any(o => o.Type == FurnitureType.Bench && cell.x >= o.Footprint.xMin - 1 && cell.x <= o.Footprint.xMax && o.Position.y - cell.y is >= 0 and < height);
        }

        // Не на дорожке, не в палисаднике, не перед баками, киоском или шкафом и не рядом с другим фонарём
        private bool IsClearForLamp(Vector2Int cell) {
            // Столб стоит на газоне за бордюром, а не посреди стоянки
            const float kerb = 0.8f;
            if (_plan.Houses.Any(h => h.Area.Contains(cell)) || _plan.Lots.Any(l => l.Contains(cell)) || _plan.Roads.Any(r => CityCurve.IsNear(r.Points, cell, r.Width / 2f + kerb))) {
                return false;
            }

            const int apart = 20, toPlants = 2, height = 17, behind = 5;
            const float toWay = 1.3f;
            return !_plan.Trails.Any(t => CityCurve.IsNear(t.Points, cell, t.HalfWidth + toWay)) && !_plan.Objects.Any(o => {
                RectInt area = o.Footprint;
                switch (o.Type) {
                    case FurnitureType.Lamppost or FurnitureType.TallLamp or FurnitureType.PowerPole:
                        return (o.Position - cell).sqrMagnitude < apart * apart;
                    case FurnitureType.FlowerStrip or FurnitureType.Bush or FurnitureType.LowFenceEnd or FurnitureType.LowFenceGreen or FurnitureType.LowFenceBlue or FurnitureType.LowFenceYellow:
                        return new RectInt(area.xMin - toPlants, area.yMin - toPlants, area.width + 2 * toPlants, area.height + 2 * toPlants).Contains(cell);
                    case FurnitureType.TransformerKiosk or FurnitureType.GasCabinet:
                        return new RectInt(area.xMin - 4, area.yMin - height, area.width + 5, height + o.Drawn.height).Contains(cell);
                    default:
                        return false;
                }
            }) && !_plan.Objects.Any(o => o.Type == FurnitureType.TrashSite && new RectInt(o.Footprint.xMin - 4, o.Footprint.yMin - height, o.Footprint.width + 7, height + o.Drawn.height + behind).Contains(cell));
        }

        // Высокий столб ниже подъезда по экрану закрыл бы дверь, а плафон — вывеску над ней
        private bool IsBelowDoor(Vector2Int cell) {
            const int height = 22, left = 3, right = 4;
            return _plan.Houses.Any(h => h.Plan.Passages.Any(p => p.IsEntrance && p.Outside == Side.South && cell.x + right >= h.Position.x + p.Area.xMin && cell.x - left < h.Position.x + p.Area.xMax && h.Position.y + p.Area.yMin - cell.y is >= 0 and < height));
        }

        // Столб не стоит на бортике площадки и не торчит из крыши веранды
        private bool IsAtPlayground(Vector2Int cell) {
            const int distance = 2, behind = 3;
            return _plan.Surfaces.Any(s => new RectInt(s.xMin - distance, s.yMin - distance, s.width + 2 * distance, s.height + 2 * distance).Contains(cell)) ||
                   _plan.Objects.Any(o => o.Type == FurnitureType.ShadePavilion && new RectInt(o.Drawn.xMin - 1, o.Drawn.yMin, o.Drawn.width + 2, o.Drawn.height + behind).Contains(cell));
        }

        // Контейнеры за оградой, одни на два-три дома: у дворового проезда, в стороне от окон, перекрёстков и детей. Где пятнадцати метров до дома нет, ближе.
        // Открытая сторона смотрит вниз: над проездом стоят вплотную или сразу за тротуаром, а сбоку перед ними мощёная площадка
        private void AddGarbage() {
            const float toCrossing = 14f, apart = 110f, housesPerSite = 2.5f, step = 3f, maxSlope = 0.2f, atKerb = 1f, behindFootway = 3f;
            const int toPlayground = 30, yard = 4, toRack = 6;
            Vector2Int size = new(FurnitureShapes.Get(FurnitureType.TrashSite).Width, FurnitureShapes.Get(FurnitureType.TrashSite).Depth);
            int left = Mathf.Max(1, Mathf.RoundToInt(_plan.Houses.Count(h => h.Plan.IsApartments) / housesPerSite));
            List<Vector2> sites = new();
            List<RectInt> poles = _plan.Objects.Where(o => o.Type is FurnitureType.PowerPole or FurnitureType.Lamppost or FurnitureType.TallLamp).Select(o => o.Footprint).ToList();
            // Сначала дворовые проезды, к улице баки выносят, только если во дворе места нет
            foreach ((bool isDrive, int toHouse) in new[] { (true, 30), (true, 24), (true, 18), (false, 30), (false, 18), (true, 12), (false, 12), (true, 8), (false, 8) }) {
                // Совсем вплотную только там, где иначе не было бы ни одной площадки
                if (toHouse < 12 && sites.Count > 0) {
                    return;
                }

                List<RectInt> near = _plan.Houses.Where(h => !h.Plan.IsUtility || h.Plan.IsShop).Select(h => Widen(h.Drawn, toHouse)).Concat(_plan.Playgrounds.Select(p => Widen(p, toPlayground))).Concat(_plan.Houses.Select(h => h.Plot)).Concat(_plan.Gardens)
                    .Concat(_plan.Objects.Where(o => o.Type == FurnitureType.CarpetRack).Select(o => Widen(o.Drawn, toRack))).ToList();
                foreach (RoadLine road in _plan.Roads.Where(r => !r.IsTrack && !r.IsPocket && r.IsDrive == isDrive).OrderBy(_ => _random.Next())) {
                    float length = CityCurve.GetLength(road.Points);
                    for (float along = size.x / 2f; along < length - size.x / 2f; along += step) {
                        (Vector2 point, Vector2 direction) = CityCurve.GetPoint(road.Points, along);
                        bool isBeside = Mathf.Abs(direction.x) <= maxSlope;
                        if (!isBeside && Mathf.Abs(direction.y) > maxSlope || _plan.Roads.Any(r => r != road && CityCurve.GetNearest(r.Points, point).distance < r.Reach + toCrossing)) {
                            continue;
                        }

                        foreach ((int side, float gap) in isBeside ? new[] { (1, atKerb), (-1, atKerb), (1, behindFootway), (-1, behindFootway) } : new[] { (0, 0f), (0, behindFootway) }) {
                            int front = isBeside ? yard : 0;
                            Vector2Int cell = side switch {
                                0 => new Vector2Int(Mathf.RoundToInt(point.x - size.x / 2f), Mathf.CeilToInt(point.y + road.Reach + gap)),
                                1 => new Vector2Int(Mathf.CeilToInt(point.x + road.Reach + gap), Mathf.RoundToInt(point.y)),
                                _ => new Vector2Int(Mathf.FloorToInt(point.x - road.Reach - gap) - size.x + 1, Mathf.RoundToInt(point.y))
                            };
                            RectInt place = new(cell.x - 1, cell.y - front, size.x + 2, size.y + 1 + front);
                            bool isOnGrass = !isBeside && gap > 0f && !new RectInt(cell.x, cell.y - 1, size.x, 1).GetCells().All(_plan.Paths.Contains);
                            // Столб не стоит в подъезде к бакам
                            RectInt drive = new() { min = new Vector2Int(Mathf.FloorToInt(Mathf.Min(point.x, cell.x)) - 1, cell.y - front - 1), max = new Vector2Int(Mathf.CeilToInt(Mathf.Max(point.x, cell.x + size.x)) + 1, cell.y + 1) };
                            bool isAtPole = isBeside && poles.Any(drive.Overlaps);
                            if (isOnGrass || isAtPole || sites.Any(s => Vector2.Distance(s, cell) < apart) || near.Any(place.Overlaps) || !_plan.IsFree(place)) {
                                continue;
                            }

                            TryAdd(FurnitureType.TrashSite, cell.x, cell.y);
                            sites.Add(cell);
                            if (isBeside) {
                                float y = cell.y - front / 2f, far = side > 0 ? cell.x + size.x - 0.5f - front / 2f : cell.x - 0.5f + front / 2f;
                                _plan.AddTrail(new List<Vector2> { new(far, y), new(point.x + side * (road.Reach - 2f), y) }, front / 2f, true);
                                _plan.Paths.UnionWith(new RectInt(cell.x, cell.y - front, size.x, front).GetCells());
                            }

                            if (--left == 0) {
                                return;
                            }

                            break;
                        }
                    }
                }
            }

            static RectInt Widen(RectInt area, int by) => new(area.xMin - by, area.yMin - by, area.width + 2 * by, area.height + 2 * by);
        }

        // Столб за домом торчал бы из-за крыши одной верхушкой
        private bool IsPoleBehindRoof(FurniturePlan item) => item.Type is FurnitureType.PowerPole or FurnitureType.Lamppost or FurnitureType.TallLamp && _plan.Houses.Any(h => item.Position.y >= h.Area.yMax && h.Drawn.Contains(item.Position));

        // Деревья и фонари помещаются на карту целиком, вместе с кроной и землёй под ними: за её краем рисовать не на чем
        private bool IsCutByEdge(FurniturePlan item) {
            const int aside = 4, front = 3;
            Vector2Int cell = item.Position;
            bool isTree = item.Type is FurnitureType.RegularTree or FurnitureType.Birch or FurnitureType.YoungTree;
            if (!isTree) {
                return item.Type is FurnitureType.Lamppost or FurnitureType.TallLamp && item.Drawn.yMax > _plan.Area.yMax;
            }

            RectInt crown = TreePlanner.GetCrown(item.Type, item.View, cell);
            bool isWide = item.Type == FurnitureType.RegularTree && item.View < TreePlanner.BigTreeViews;
            int left = Mathf.Min(crown.xMin, isWide ? cell.x - aside : cell.x), right = Mathf.Max(crown.xMax, isWide ? cell.x + aside + 2 : cell.x);
            return left < _plan.Area.xMin || right > _plan.Area.xMax || cell.y - front < _plan.Area.yMin || crown.yMax + 1 > _plan.Area.yMax;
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
