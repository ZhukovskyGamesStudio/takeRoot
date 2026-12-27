using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    // Превращает клетку города в план района: дома стоят там же, где на карте города, но уже с комнатами и участками
    public class DistrictGenerator {
        private const int Tiles = CityCells.TilesPerMeter;

        // Пока не прошли все стили, ни один не повторяется
        private const int CarColors = 5;
        private const int StylesInTurn = 6, LowRiseStyles = 3, ShedStyles = 2, TallStyles = 8, ApartmentStyles = 9;

        // Кирпич без отделки нарисован только для первого этажа
        private const int BrickStyle = 0;

        // Дом чуть сдвигается, если на месте с карты он не помещается
        private const int MaxShift = 8, MaxShedShift = 12, PlansPerHouse = 4;
        private const int MapEdge = 3;

        // Столько рисунков берёзы в конфиге
        private const int BirchViews = 3;

        // Столько же и яблонь: их рисунки идут следом
        private const int BigTreeViews = 3, NoView = -1;
        private const int CrownOverRoof = 3, TrunkHeight = 8;
        private const int SideGap = 5, ApartmentsSideGap = 4, FrontGap = 7, ApartmentsFrontGap = 5;

        // Лавочки и дорожки у подъездов деревья не закрывают
        private const int EntrancesDepth = 9, UtilityFront = 5, ShopMargin = 8;
        private const int PathWidth = 4, MaxPathLength = 60;
        private const float PavedPath = 1.6f;
        private const float PoleDistance = 56f, LampDistance = 44f;

        private readonly Random _random;
        private readonly HouseGenerator _houses;
        private readonly ApartmentHouseGenerator _apartments;
        private readonly UtilityBuildingGenerator _utility;
        private readonly SchoolGenerator _schools;
        private readonly KindergartenGenerator _kindergartens;
        private readonly CityPlan _city;
        private readonly RectInt _cityArea;
        private readonly Vector2Int _cell;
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
            _cityArea = CityCells.GetArea(cell);
        }

        public DistrictPlan Generate() {
            _plan = new DistrictPlan { Area = new RectInt(Vector2Int.zero, _cityArea.size * Tiles) };
            AddRoads();
            CourtyardPlanner courtyards = new(_random, _plan);
            foreach (CityBuilding building in _city.Buildings.Where(b => CityCells.IsPublic(b) && b.Area.Overlaps(_cityArea))) {
                AddPublic(building, courtyards);
            }

            foreach (CityBuilding building in _city.Buildings.Where(b => CityCells.IsApartments(b) && b.Area.Overlaps(_cityArea)).OrderBy(CityCells.IsEndOn)) {
                AddApartments(building);
            }

            foreach (CityBuilding building in _city.Buildings.Where(b => b.Kind == BuildingKind.PrivateHouse && b.Area.Overlaps(_cityArea)).OrderBy(b => b.Area.y).ThenBy(b => b.Area.x)) {
                AddHouse(building);
            }

            foreach (CityBuilding building in _city.Buildings.Where(b => (b.Kind == BuildingKind.Shop || CityCells.IsSupermarket(b)) && _cityArea.Contains(Vector2Int.FloorToInt(b.Area.center)))) {
                AddShop(building);
            }

            NumberHouses();
            ChooseStyles();
            ChooseApartmentStyles();
            if (_plan.Houses.Any(h => h.Plan.IsLowRise)) {
                ChooseLowRiseStyles();
            }

            List<PlacedHouse> apartments = _plan.Houses.Where(h => h.Plan.IsApartments).ToList();
            foreach (PlacedHouse house in apartments) {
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

            foreach (PlacedHouse house in _plan.Houses.Where(h => !h.Plan.IsUtility || h.Plan.IsShop)) {
                AddPaths(house);
                foreach (PassagePlan door in house.Plan.Passages.Where(p => p.IsToShop && !p.IsMirrored)) {
                    // У двойных дверей вторая створка справа
                    AddPorchThings(house, house.Plan.IsSupermarket ? new RectInt(door.Area.position, new Vector2Int(2 * door.Area.width, 1)) : door.Area);
                }
            }

            AddRoadside();
            new PlotPlanner(_plan).Divide();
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
            foreach (PlacedHouse house in apartments) {
                courtyards.AddCars(house);
                courtyards.AddPlayground(house);
            }

            new CommonGroundPlanner(_random, _plan).PlanAll();

            AddAlongRoads(FurnitureType.PowerPole, PoleDistance, 1, r => r.IsStreet && !r.HasSidewalks);
            AddAlongRoads(FurnitureType.Lamppost, LampDistance, -1, r => r.HasSidewalks || r.IsDrive && !r.IsPocket);
            AddGarbage();
            AddTrees();
            _plan.RemoveObjects(IsCutByEdge);
            Vector2 center = _plan.Area.center;
            _plan.StartHouse = _plan.Houses.Where(h => h.Plan.IsPrivate || h.Plan.IsApartments).OrderBy(h => (h.Area.center - center).sqrMagnitude).First();
            return _plan;
        }

        private Vector2 ToTiles(Vector2 point) => (point - _cityArea.min) * Tiles;

        private void AddRoads() {
            RectInt near = new(_cityArea.min - Vector2Int.one * 20, _cityArea.size + Vector2Int.one * 40);
            foreach (CityStreet street in _city.Streets) {
                if (!IsNear(street.Points, near)) {
                    continue;
                }

                RoadLine road = new() {
                    Points = CutToArea(street.Points.Select(ToTiles).ToList()), Name = street.Name, HasSidewalks = !street.IsRural, IsRough = street.IsRural && !street.IsDirt, HasMarking = street.Kind <= StreetKind.District,
                    Width = street.Kind switch { StreetKind.Main => 18f, StreetKind.District => 14f, StreetKind.Local => 11f, _ => 8f }
                };
                // Между дворами места мало: тротуар сразу за бордюром
                if (street.Kind == StreetKind.Driveway) {
                    (road.Lawn, road.Sidewalk) = (0.5f, 3f);
                }

                _plan.Roads.Add(road);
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

        private void AddHouse(CityBuilding building) {
            RectInt place = new(Vector2Int.RoundToInt(ToTiles(building.Area.min)), building.Area.size * Tiles);
            (RoadLine road, Vector2 nearest) = FindRoad(place.center);
            Vector2 toRoad = nearest - place.center;
            Side street = Mathf.Abs(toRoad.y) >= Mathf.Abs(toRoad.x) ? toRoad.y < 0f ? Side.South : Side.North : toRoad.x < 0f ? Side.West : Side.East;
            for (int i = 0; i < PlansPerHouse; i++) {
                HousePlan plan = _houses.Generate(PickScheme(street, building.Storeys > 1), street == Side.North);
                Vector2Int position = new(Mathf.RoundToInt(place.center.x - plan.Size.x / 2f), street == Side.North ? place.yMax - plan.Size.y : place.yMin);
                PlacedHouse house = new() { Plan = plan, Position = position, Street = street, StreetName = road?.Name, HasCanopy = _random.Chance(0.5f) };
                if (TryFit(house)) {
                    _plan.AddHouse(house);
                    return;
                }
            }
        }

        // У дома длинной стороной к нам подъезды всегда с нашей стороны, где бы ни была улица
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
            for (int sections = CityCells.CountSections(building, part); sections > 0; sections--) {
                HousePlan plan = _apartments.Generate(sections, building.Storeys, Side.South, isLowRise, building.HasShop);
                // Башню у самого края клетки укоротить нельзя, она чуть отодвигается от него
                int left = Mathf.Clamp(Mathf.RoundToInt(place.center.x - plan.Size.x / 2f), MapEdge, _plan.Area.xMax - MapEdge - plan.Size.x);
                PlacedHouse house = new() { Plan = plan, Position = new Vector2Int(left, place.yMin), StyleNumber = building.Style, Street = Side.South, StreetName = FindRoad(place.center).road?.Name };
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
        private void AddParking(CityBuilding building) {
            const int maxLane = 60, stall = 6, aside = 4, columnWidth = 34;
            const float carChance = 0.75f;
            RectInt lot = new(Vector2Int.RoundToInt(ToTiles(building.Area.min)), building.Area.size * Tiles);
            RectInt wide = new(lot.position - Vector2Int.one * 2, lot.size + Vector2Int.one * 4);
            if (wide.GetCells().Any(c => !_plan.Area.Contains(c) || _plan.RoadCells.Contains(c)) || _plan.Houses.Any(h => h.Drawn.Overlaps(wide) || h.Grounds.Overlaps(wide))) {
                return;
            }

            // На большой стоянке несколько проездов, вдоль ближнего края они соединены
            int columns = lot.width / columnWidth, margin = (lot.width - columns * columnWidth) / 2, connection = columns > 1 ? stall : 0;
            List<(Vector2 from, Vector2 to)> lanes = new();
            foreach ((int x, Vector2Int step) in Enumerable.Range(0, columns).SelectMany(i => new[] { Vector2Int.up, Vector2Int.down }.Select(s => (lot.xMin + margin + i * columnWidth + columnWidth / 2, s)))) {
                Vector2Int start = new(x, step.y > 0 ? lot.yMax : lot.yMin - 1);
                for (int i = 0; i < maxLane; i++) {
                    Vector2Int cell = start + step * i;
                    if (_plan.Houses.Any(h => h.Drawn.Overlaps(new RectInt(cell.x - aside, cell.y, 2 * aside, 1)) || h.Grounds.Contains(cell))) {
                        break;
                    }

                    if (_plan.Roads.Any(r => r.IsPaved && CityCurve.GetNearest(r.Points, cell).distance < 1f)) {
                        lanes.Add((new Vector2(x, lot.center.y), cell));
                        break;
                    }
                }
            }

            if (lanes.Count == 0) {
                return;
            }

            (Vector2 from, Vector2 to) = lanes.OrderBy(l => (l.from - l.to).sqrMagnitude).First();
            _plan.Lots.Add(lot);
            _plan.RoadCells.UnionWith(lot.GetCells());
            AddRoad(new RoadLine { Points = new List<Vector2> { from, to }, Width = CourtyardPlanner.DriveWidth, IsDrive = true, IsPocket = true });
            (FurnitureType type, int color) previous = default;
            foreach (int left in Enumerable.Range(0, columns).Select(i => lot.xMin + margin + i * columnWidth).SelectMany(c => new[] { c + 1, c + columnWidth - 11 })) {
                for (int row = lot.yMin + 2 + connection; row + stall <= lot.yMax; row += stall) {
                    _plan.Markings.Add(new Rect(left - 0.5f, row - 1.2f, 11f, CourtyardPlanner.LineWidth));
                    if (_random.Chance(carChance)) {
                        // Соседние машины разного цвета
                        previous = (_random.Chance(0.5f) ? FurnitureType.CarSedan : FurnitureType.CarHatchback, (previous.color + _random.Range(1, CarColors - 1)) % CarColors);
                        _plan.AddObject(new FurniturePlan { Type = previous.type, Position = new Vector2Int(left + 1, row), IsMirrored = _random.Chance(0.5f), View = previous.color });
                    }
                }
            }
        }

        // Воротами и дверью всегда к нам. Перед гаражами асфальт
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

                // Гараж, к которому не подъехать, никому не нужен
                List<Vector2> lane = isGarages ? courtyards.FindLane(house, house.Area.yMin - laneDistance) : null;
                if (isGarages && lane == null && !new RectInt(house.Area.xMin, house.Area.yMin - 2 * laneDistance, house.Area.width, 2 * laneDistance).GetCells().Any(_plan.RoadCells.Contains)) {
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
            for (int sections = place.height / ApartmentSection.Length; sections > 0; sections--) {
                if (TryAddEndOnApartments(building, place, sections)) {
                    return;
                }
            }

            Debug.LogWarning($"No place for end-on apartments at {place}");
        }

        private bool TryAddEndOnApartments(CityBuilding building, RectInt place, int sections) {
            const int yardWidth = 36;
            int length = ApartmentSection.GetLength(sections);
            // Дом, начало которого в соседней клетке, доходит до своего настоящего дальнего конца
            int y = building.Area.yMin < _cityArea.yMin ? place.yMax - length : place.yMin;
            // Дом у самого края клетки чуть отодвигается от него вместе с крыльцом
            const int edge = MapEdge + EndOnApartmentSection.PorchDepth;
            int left = Mathf.Clamp(Mathf.RoundToInt(place.center.x - ApartmentSection.Depth / 2f), edge, _plan.Area.xMax - edge - ApartmentSection.Depth);
            RectInt west = new(left - yardWidth, y, yardWidth, length), east = new(left + ApartmentSection.Depth, y, yardWidth, length);
            int CountTaken(RectInt yard) => yard.GetCells().Count(c => !_plan.Area.Contains(c) || _plan.RoadCells.Contains(c) || _plan.Houses.Any(h => h.Drawn.Contains(c)));
            bool isLowRise = CityCells.IsLowRise(building);
            Side[] sides = building.Yard is { } inner ? new[] { inner } : CountTaken(west) < CountTaken(east) ? new[] { Side.West, Side.East } : new[] { Side.East, Side.West };
            foreach (Side side in sides) {
                PlacedHouse house = new() { Plan = _apartments.Generate(sections, building.Storeys, side, isLowRise, building.HasShop), StyleNumber = building.Style, Street = side, StreetName = FindRoad(place.center).road?.Name };
                // Дом короче настоящего, поэтому может стоять у любого из его концов
                foreach (int start in new[] { y, place.yMin, place.yMax - length }.Distinct()) {
                    house.Position = new Vector2Int(side == Side.West ? left - EndOnApartmentSection.PorchDepth : left, start);
                    if (TryFit(house)) {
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

        private bool TryFit(PlacedHouse house) {
            Vector2Int start = house.Position;
            int reach = house.Plan.IsSheds ? MaxShedShift : MaxShift;
            foreach (Vector2Int shift in new RectInt(-reach, -reach, reach * 2 + 1, reach * 2 + 1).GetCells().OrderBy(s => s.sqrMagnitude)) {
                house.Position = start + shift;
                if (IsPlaceFree(house) && (!house.Plan.IsSheds || IsShedPlaceFree(house))) {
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

        private bool IsPlaceFree(PlacedHouse house) {
            RectInt area = house.Area, drawn = house.Drawn;
            if (area.xMin < MapEdge || area.xMax > _plan.Area.xMax - MapEdge || area.yMin < MapEdge || drawn.yMax > _plan.Area.yMax) {
                return false;
            }

            if (_plan.Houses.Any(h => h.Grounds.Overlaps(area))) {
                return false;
            }

            int side = house.Plan.IsApartments ? ApartmentsSideGap : SideGap;
            RectInt wide = new(area.xMin - side, area.yMin - FrontGap, area.width + 2 * side, drawn.yMax - area.yMin + FrontGap);
            if (_plan.Houses.Any(h => wide.Overlaps(h.Area) || new RectInt(area.xMin - side, area.yMin - 2, area.width + 2 * side, area.height).Overlaps(h.Drawn))) {
                return false;
            }

            // Высокий дом закрывает собой проезд за ним, как и настоящий
            int top = house.Plan.IsApartments || house.Plan.IsPublic ? area.yMax : drawn.yMax, front = house.Plan.IsApartments ? ApartmentsFrontGap : FrontGap;
            RectInt yard = new(area.xMin - 3, area.yMin - front, area.width + 6, top - area.yMin + front);
            return !yard.GetCells().Any(_plan.RoadCells.Contains);
        }

        // По порядку вдоль улицы, на одной стороне нечётные, на другой чётные. Таблички есть только нечётные, поэтому они у домов, которые видно спереди
        private void NumberHouses() {
            foreach (IGrouping<string, PlacedHouse> street in _plan.Houses.GroupBy(h => h.StreetName ?? "")) {
                int odd = 1, even = 2;
                foreach (PlacedHouse house in street.OrderBy(h => h.Position.x + h.Position.y * 0.1f)) {
                    ref int number = ref house.IsStreetOnNorth ? ref even : ref odd;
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
            int x = shop.Position.x + door.xMin, y = shop.Area.yMin - 1;
            bool isMirrored = _random.Chance(0.5f);
            int Beside(FurnitureType type, bool isLeft) => isLeft ? x - gap - FurnitureShapes.Get(type).Width : x + door.width + gap;
            TryAdd(FurnitureType.Bench, Beside(FurnitureType.Bench, isMirrored), y);
            TryAdd(FurnitureType.GarbageBin, Beside(FurnitureType.GarbageBin, !isMirrored), y);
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
                    _plan.AddTrail(new List<Vector2> { door + Vector2.down, new(door.x, house.Area.yMin - CommonGroundPlanner.FootwayDistance - CommonGroundPlanner.FootwayHalfWidth + PavedPath) }, PavedPath, true);
                    _plan.Paths.UnionWith(new RectInt(house.Position.x + far.Area.xMin - 1, house.Area.yMin - PathWidth, PathWidth, PathWidth).GetCells().Where(_plan.IsFree).ToList());
                }
            }

            foreach (PassagePlan entrance in entrances) {
                int x = house.Position.x + entrance.Area.xMin - (PathWidth - entrance.Area.width) / 2;
                // У дома торцом к нам от двери тамбура сначала вниз, потом вбок к проезду
                int front = house.Plan.IsEndOn ? house.Position.y + entrance.Area.yMin : house.Area.yMin;
                RectInt start = new(x, house.IsStreetOnNorth ? house.Area.yMax : front - PathWidth, PathWidth, PathWidth);
                Vector2Int step = house.Street switch { Side.North => Vector2Int.up, Side.South => Vector2Int.down, Side.West => Vector2Int.left, _ => Vector2Int.right };
                List<Vector2Int> cells = start.GetCells().ToList();
                for (int i = 1; i < MaxPathLength; i++) {
                    List<Vector2Int> row = new RectInt(start.position + step * i, start.size).GetCells().Where(c => !cells.Contains(c)).ToList();
                    if (!house.Plan.IsPrivate && row.All(c => !_plan.Area.Contains(c))) {
                        Vector2 first = start.center - Vector2.one / 2f;
                        _plan.AddTrail(new List<Vector2> { new(first.x, start.yMax - 1), first, first + (Vector2)step * (i + PathWidth) }, PavedPath, true);
                        break;
                    }

                    if (row.Any(c => !_plan.Area.Contains(c) || IsBehindFence(house, c) || _plan.IsBuilt(c) && !_plan.RoadCells.Contains(c) && !_plan.Paths.Contains(c))) {
                        cells.Clear();
                        break;
                    }

                    // На повороте проезда дорожка упирается в асфальт только серединой
                    if (row.All(c => _plan.RoadCells.Contains(c) || _plan.Paths.Contains(c)) || !house.Plan.IsPrivate && _plan.RoadCells.Contains(Vector2Int.RoundToInt(start.center - Vector2.one / 2f) + step * (i + 1))) {
                        // До самого асфальта: обочина не ровная
                        Vector2 first = start.center - Vector2.one / 2f;
                        Vector2 door = new(first.x, house.IsStreetOnNorth ? start.yMin : start.yMax - 1);
                        _plan.AddTrail(new List<Vector2> { door, first, first + (Vector2)step * (i + PathWidth) }, house.Plan.IsPrivate ? TrailLine.Narrow : PavedPath, true);
                        break;
                    }

                    cells.AddRange(row);
                }

                _plan.Paths.UnionWith(cells);
                if (cells.Count > 0 || !entrance.IsToShop && !house.Plan.IsApartments) {
                    continue;
                }

                // У подъезда в боковой стене обходить нечего. Порог в любом случае свободен
                if (house.Plan.IsEndOn && !entrance.IsToShop || !TryAddPathAround(house, entrance)) {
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

        private void AddRoadside() {
            RoadsidePlanner roadside = new(_random, _plan);
            List<CityBuilding> near = _city.Buildings.Where(b => _cityArea.Contains(Vector2Int.FloorToInt(b.Area.center))).ToList();
            foreach (CityBuilding stop in near.Where(b => b.Kind == BuildingKind.BusStop)) {
                roadside.AddBusStop(ToTiles(stop.Area.center));
            }

            foreach (CityBuilding kiosk in near.Where(b => b.Kind == BuildingKind.Kiosk)) {
                roadside.AddKiosk(ToTiles(kiosk.Area.center));
            }
        }

        // Вдоль улицы у самой обочины: столбы с одной стороны, фонари с другой
        private void AddAlongRoads(FurnitureType type, float distance, int side, System.Func<RoadLine, bool> isSuitable) {
            const float gap = 1.6f;
            foreach (RoadLine road in _plan.Roads.Where(isSuitable)) {
                float length = CityCurve.GetLength(road.Points);
                for (float along = _random.Range(4f, distance); along < length; along += distance) {
                    for (float shift = 0f; shift < distance / 2f; shift += 2f) {
                        (Vector2 point, Vector2 direction) = CityCurve.GetPoint(road.Points, along + shift);
                        Vector2Int cell = Vector2Int.RoundToInt(point + Vector2.Perpendicular(direction) * side * (road.Reach + gap));
                        if (!IsNearBench(cell) && !IsAtPlayground(cell) && TryAdd(type, cell.x, cell.y)) {
                            break;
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

        // Столб не стоит на бортике площадки и не торчит из крыши веранды
        private bool IsAtPlayground(Vector2Int cell) {
            const int distance = 2, behind = 3;
            return _plan.Surfaces.Any(s => new RectInt(s.xMin - distance, s.yMin - distance, s.width + 2 * distance, s.height + 2 * distance).Contains(cell)) ||
                   _plan.Objects.Any(o => o.Type == FurnitureType.ShadePavilion && new RectInt(o.Drawn.xMin - 1, o.Drawn.yMin, o.Drawn.width + 2, o.Drawn.height + behind).Contains(cell));
        }

        // Одна площадка с баком на весь район
        private void AddGarbage() {
            const float toDoor = 14f;
            List<Vector2> doors = _plan.Houses.SelectMany(h => h.Plan.Passages.Where(p => p.IsEntrance).Select(p => h.Position + p.Area.center)).ToList();
            foreach (RoadLine road in _plan.Roads.OrderBy(_ => _random.Next())) {
                float length = CityCurve.GetLength(road.Points);
                for (float along = 10f; along < length; along += 5f) {
                    (Vector2 point, Vector2 direction) = CityCurve.GetPoint(road.Points, along);
                    Vector2Int cell = Vector2Int.RoundToInt(point + Vector2.Perpendicular(direction) * (road.Reach + 2.5f));
                    if (_plan.IsFree(new RectInt(cell.x - 1, cell.y - 1, 7, 4)) && doors.All(d => Vector2.Distance(d, cell) > toDoor) && _plan.Houses.All(h => !h.Drawn.Contains(cell) && !h.Plot.Contains(cell))) {
                        TryAdd(FurnitureType.GarbageContainer, cell.x, cell.y);
                        TryAdd(FurnitureType.GarbageBin, cell.x + 3, cell.y);
                        _plan.AddTrail(new List<Vector2> { cell, cell + Vector2.right * 4f }, 3f, true);
                        return;
                    }
                }
            }
        }

        // Середина каждой длинной тропы
        private HashSet<Vector2Int> _wideTrails = new();

        // Рядами вдоль улиц и домов, рощами только вдали от домов, посреди двора почти нет. Крона может заходить на край крыши, но не закрывает фасад и дорогу
        private void AddTrees() {
            const int attempts = 5000, yardDistance = 13, commonDistance = 24, groveDistance = 8, lived = 40, hedgeDistance = 16, lawnDistance = 30;
            const float grove = 0.6f;
            List<Vector2Int> trees = new();
            _wideTrails = _plan.Trails.Where(t => CityCurve.GetLength(t.Points) > 20f).SelectMany(t => Enumerable.Range(0, Mathf.CeilToInt(CityCurve.GetLength(t.Points))).Select(i => Vector2Int.RoundToInt(CityCurve.GetPoint(t.Points, i).point))).ToHashSet();
            foreach (RoadLine road in _plan.Roads.Where(r => r.HasSidewalks)) {
                AddTreeRow(trees, road.Points, road.Reach + 5f, 13f, 0.75f);
            }

            foreach (PlacedHouse house in _plan.Houses.Where(h => h.Plan.IsApartments)) {
                AddHouseTrees(trees, house);
            }

            // Вдоль проездов и просёлков деревья выросли сами
            foreach (RoadLine road in _plan.Roads.Where(r => !r.HasSidewalks && !r.IsYard && CityCurve.GetLength(r.Points) > 40f)) {
                AddTreeRow(trees, road.Points, road.Reach + 4f, 12f, 0.5f);
            }

            List<RectInt> yards = _plan.Houses.Where(h => !h.Plan.IsPrivate).Select(h => new RectInt(h.Area.min - Vector2Int.one * lived, h.Area.size + Vector2Int.one * (2 * lived))).ToList();
            float noise = _random.Range(0f, 1000f);
            List<RectInt> courts = _plan.Roads.Select(r => r.CourtGround).Where(c => c.width > 0).ToList();
            for (int i = 0; i < attempts; i++) {
                Vector2Int cell = new(_random.Range(_plan.Area.xMin + 5, _plan.Area.xMax - 7), _random.Range(_plan.Area.yMin + 2, _plan.Area.yMax - 15));
                bool isInYard = _plan.Houses.Any(h => h.Plot.Contains(cell));
                bool isGrove = Mathf.PerlinNoise(noise + cell.x / 45f, noise + cell.y / 45f) > grove, isCourt = courts.Any(c => c.Contains(cell)), isCommon = isCourt || yards.Any(y => y.Contains(cell));
                // У школы и детского сада деревья стоят вдоль ограды, на лужайке их мало
                RectInt grounds = _plan.Houses.Find(h => h.Grounds.Contains(cell))?.Grounds ?? default;
                bool isLawn = grounds.Contains(cell) && Mathf.Min(cell.x - grounds.xMin, grounds.xMax - cell.x, cell.y - grounds.yMin) > hedgeDistance;
                int distance = isLawn ? lawnDistance : isInYard ? yardDistance : isCommon ? commonDistance : groveDistance;
                if (isInYard || isCommon || isGrove) {
                    TryAddTree(trees, isInYard ? FurnitureType.RegularTree : ChooseTree(), cell, distance);
                }
            }
        }

        // Больше всего лип с ровной кроной, берёз меньше
        private FurnitureType ChooseTree() => _random.Chance(0.25f) ? FurnitureType.Birch : _random.Chance(0.65f) ? FurnitureType.RegularTree : FurnitureType.YoungTree;

        // Полосой за домом, у торцов и через проезд от подъездов. В каждой полосе чаще всего одна порода
        private void AddHouseTrees(List<Vector2Int> trees, PlacedHouse house) {
            const int step = 10, behind = 2, aside = 7, chanceToSkip = 3;
            RectInt area = house.Area, drawn = house.Drawn;
            int front = area.yMin - (house.Plan.IsEndOn ? 17 : 32);
            foreach ((Vector2Int from, Vector2Int to) in new[] { (new Vector2Int(area.xMin, drawn.yMax + behind), new Vector2Int(area.xMax, drawn.yMax + behind)), (new Vector2Int(area.xMin, front), new Vector2Int(area.xMax, front)),
                         (new Vector2Int(area.xMin - aside, area.yMin), new Vector2Int(area.xMin - aside, drawn.yMax)), (new Vector2Int(area.xMax + aside, area.yMin), new Vector2Int(area.xMax + aside, drawn.yMax)) }) {
                FurnitureType main = ChooseTree();
                float length = Vector2.Distance(from, to);
                for (float along = _random.Range(0f, step); along <= length; along += step + _random.Range(-3f, 5f)) {
                    Vector2Int cell = Vector2Int.RoundToInt(Vector2.Lerp(from, to, along / length)) + new Vector2Int(_random.Range(-1, 1), _random.Range(-2, 2));
                    if (_random.Range(0, chanceToSkip) > 0) {
                        FurnitureType type = _random.Chance(0.7f) ? main : ChooseTree();
                        // Широкой кроне между домами тесно, там растёт берёза или молодое деревце
                        if (!TryAddTree(trees, type, cell, step - 1) && !TryAddTree(trees, FurnitureType.Birch, cell, step - 1)) {
                            TryAddTree(trees, FurnitureType.YoungTree, cell, step - 1);
                        }
                    }
                }
            }
        }

        private void AddTreeRow(List<Vector2Int> trees, List<Vector2> points, float aside, float step, float chance) {
            float length = CityCurve.GetLength(points);
            foreach (int side in new[] { -1, 1 }) {
                FurnitureType main = ChooseTree();
                for (float along = _random.Range(2f, step); along < length; along += step) {
                    (Vector2 point, Vector2 direction) = CityCurve.GetPoint(points, along);
                    Vector2Int cell = Vector2Int.RoundToInt(point + Vector2.Perpendicular(direction) * (side * aside));
                    if (_random.Chance(chance)) {
                        TryAddTree(trees, _random.Chance(0.75f) ? main : ChooseTree(), cell, step * 0.7f);
                    }
                }
            }
        }

        private bool TryAddTree(List<Vector2Int> trees, FurnitureType type, Vector2Int cell, float distance) {
            if (trees.Any(t => (t - cell).sqrMagnitude < distance * distance)) {
                return false;
            }

            int view = ChooseTreeView(type, cell);
            if (view == NoView || IsCovering(cell, GetCrown(type, view, cell)) || IsNearBorder(type, view, cell) || IsNearRoof(type, view, cell)) {
                return false;
            }

            FurniturePlan twin = _plan.Objects.Where(o => o.Type == type && o.View == view).OrderBy(o => (o.Position - cell).sqrMagnitude).FirstOrDefault();

            FurniturePlan tree = new() { Type = type, Position = cell, View = view, IsMirrored = twin != null ? !twin.IsMirrored : _random.Chance(0.5f) };
            if (!_plan.IsFree(tree.Footprint)) {
                return false;
            }

            _plan.AddObject(tree);
            trees.Add(cell);
            return true;
        }

        // Рядом одинаковых рисунков нет. На частных участках больше всего яблонь
        private int ChooseTreeView(FurnitureType type, Vector2Int cell) {
            const int sameDistance = 20, bigDistance = 48, appleDistance = 14;
            if (type == FurnitureType.YoungTree) {
                return 0;
            }

            PlacedHouse owner = type == FurnitureType.RegularTree ? _plan.Houses.FirstOrDefault(h => h.Plot.Contains(cell)) : null;
            bool isPlot = owner?.Plan.IsPrivate ?? false, isApple = owner != null && _random.Chance(0.65f);
            List<int> views = Enumerable.Range(isApple ? BigTreeViews : 0, type == FurnitureType.Birch ? BirchViews : BigTreeViews).OrderBy(_ => _random.Next()).ToList();
            int best = views.OrderByDescending(v => GetTwinDistance(type, v, cell, sameDistance)).First();
            if (!isPlot || !isApple && GetTwinDistance(type, best, cell, bigDistance) >= bigDistance) {
                return best;
            }

            // Рядом с домом двойники заметнее всего: лучше без дерева, чем второе такое же
            int apple = Enumerable.Range(BigTreeViews, BigTreeViews).OrderByDescending(v => GetTwinDistance(type, v, cell, bigDistance)).First();
            return GetTwinDistance(type, apple, cell, bigDistance) >= appleDistance ? apple : NoView;
        }

        private float GetTwinDistance(FurnitureType type, int view, Vector2Int cell, int limit) {
            return _plan.Objects.Where(o => o.Type == type && o.View == view).Select(o => Mathf.Min((o.Position - cell).magnitude, limit)).DefaultIfEmpty(limit).Min();
        }

        // Край крыши не режет ни корни, ни вытоптанный круг
        private bool IsNearRoof(FurnitureType type, int view, Vector2Int cell) {
            int aside = type == FurnitureType.RegularTree && view < BigTreeViews ? 5 : 3, width = FurnitureShapes.Get(type).Width;
            return _plan.Houses.Any(h => new RectInt(h.Drawn.xMin - aside - width + 1, h.Drawn.yMin, h.Drawn.width + 2 * aside + width - 1, h.Drawn.height).Contains(cell));
        }

        // Ствол не врастает в изгородь и забор, вытоптанное под ним не выходит за них, а крона не закрывает изгородь
        private bool IsNearBorder(FurnitureType type, int view, Vector2Int cell) {
            bool isWide = type == FurnitureType.RegularTree && view < BigTreeViews;
            int aside = isWide ? 4 : 3, up = isWide ? 3 : 2;
            int width = FurnitureShapes.Get(type).Width;
            RectInt ground = new(cell.x - aside, cell.y - up, width + 2 * aside, 2 * up + 2);
            const int crownBottom = 5;
            RectInt crown = GetCrown(type, view, cell);
            crown = new RectInt(crown.xMin + 1, cell.y + crownBottom, crown.width - 2, crown.height - crownBottom);
            return _plan.Fences.Any(f => f.Area.Overlaps(ground)) || _plan.Objects.Any(o => o.Type == FurnitureType.Bush && (o.Footprint.Overlaps(ground) || o.Footprint.Overlaps(crown)));
        }

        // Деревья и фонари помещаются на карту целиком, вместе с кроной и землёй под ними: за её краем рисовать не на чем
        private bool IsCutByEdge(FurniturePlan item) {
            const int aside = 4, front = 3;
            Vector2Int cell = item.Position;
            bool isTree = item.Type is FurnitureType.RegularTree or FurnitureType.Birch or FurnitureType.YoungTree;
            if (!isTree) {
                return item.Type == FurnitureType.Lamppost && item.Drawn.yMax > _plan.Area.yMax;
            }

            RectInt crown = GetCrown(item.Type, item.View, cell);
            bool isWide = item.Type == FurnitureType.RegularTree && item.View < BigTreeViews;
            int left = Mathf.Min(crown.xMin, isWide ? cell.x - aside : cell.x), right = Mathf.Max(crown.xMax, isWide ? cell.x + aside + 2 : cell.x);
            return left < _plan.Area.xMin || right > _plan.Area.xMax || cell.y - front < _plan.Area.yMin || crown.yMax + 1 > _plan.Area.yMax;
        }

        private static RectInt GetCrown(FurnitureType type, int view, Vector2Int cell) => type switch {
            FurnitureType.Birch => new RectInt(cell.x - 3, cell.y, 7, 18),
            FurnitureType.YoungTree => new RectInt(cell.x - 2, cell.y, 5, 9),
            _ => view < BigTreeViews ? new RectInt(cell.x - 5, cell.y, 12, 14) : new RectInt(cell.x - 3, cell.y, 8, 9)
        };

        private bool IsCovering(Vector2Int cell, RectInt crown) {
            // Кроной не закрывают тропу, а стволом не жмутся к бордюру и сушилке
            const int maxOnTrail = 6, toRoad = 3, toRope = 4;
            RectInt nearTrunk = new(cell.x - toRoad, cell.y - toRoad, 2 * toRoad + 1, toRoad), aroundRope = new(cell.x - toRope, cell.y - toRope - 4, 2 * toRope + 1, 2 * toRope + 4);
            if (nearTrunk.GetCells().Any(_plan.RoadCells.Contains) || _plan.Objects.Any(o => o.Type == FurnitureType.Clothesline && o.Footprint.Overlaps(aroundRope)) || _wideTrails.Count(p => crown.Contains(p)) > maxOnTrail) {
                return true;
            }

            RectInt trunk = new(cell.x - 1, cell.y - 1, 4, 4), behind = new(crown.xMin, cell.y - 1, crown.width, TrunkHeight);
            return !_plan.IsFree(trunk) || _plan.Playgrounds.Any(crown.Overlaps) || _plan.Grounds.Any(crown.Overlaps) || _plan.Objects.Any(o => o.Type is FurnitureType.CarSedan or FurnitureType.CarHatchback or FurnitureType.Clothesline or FurnitureType.Tyres or FurnitureType.VegetableBed or FurnitureType.Mailbox && crown.Overlaps(o.Footprint)) || _plan.Pavilions.Any(p => crown.Overlaps(p.Drawn)) || crown.GetCells().Any(c => _plan.RoadCells.Contains(c)) || _plan.Houses.Any(h => crown.Overlaps(GetFacade(h)) || crown.Overlaps(GetRoof(h)) || GetPorches(h).Any(crown.Overlaps)) ||
                   _plan.Objects.Any(o => o.Type != FurnitureType.Bush && o.Footprint.Overlaps(behind));
        }

        private static RectInt GetFacade(PlacedHouse house) {
            int front = house.Plan.IsApartments || house.Plan.IsPublic ? EntrancesDepth : house.Plan.IsUtility ? UtilityFront : 1;
            return new RectInt(house.Area.xMin, house.Area.yMin - front, house.Area.width, PlacedHouse.RoofHeight + house.Lift + front);
        }

        // Входные тамбуры дома, стоящего к нам торцом
        private static IEnumerable<RectInt> GetPorches(PlacedHouse house) {
            return !house.Plan.IsEndOn ? Enumerable.Empty<RectInt>()
                : house.Plan.GetBlocks().Skip(1).Select(b => new RectInt(b.xMin + house.Position.x - 1, b.yMin + house.Position.y - EntrancesDepth, b.width + 2, b.height + PlacedHouse.RoofHeight + EntrancesDepth));
        }

        private static RectInt GetRoof(PlacedHouse house) {
            RectInt drawn = house.Drawn;
            // У стены в несколько этажей дерево росло бы прямо из неё
            if (house.Plan.IsApartments || house.Plan.IsPublic) {
                return drawn;
            }

            return new RectInt(drawn.xMin + CrownOverRoof, drawn.yMin, drawn.width - 2 * CrownOverRoof, drawn.height);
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
