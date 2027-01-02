using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    // Ставит на план настоящие дома с комнатами туда, где город их нарисовал
    public class HousePlanner {
        // Пока не прошли все стили, ни один не повторяется
        private const int StylesInTurn = 6, LowRiseStyles = 3, ShedStyles = 2, TallStyles = 8, ApartmentStyles = 9;

        // Кирпич без отделки нарисован только для первого этажа
        private const int BrickStyle = 0;

        // Дом чуть сдвигается, если на месте с карты он не помещается
        private const int MaxShift = 8, MaxShedShift = 12, PlansPerHouse = 4;

        private const int SideGap = 5, ApartmentsSideGap = 4, FrontGap = 7, ApartmentsFrontGap = 5;

        // Ворота открываются прямо на общий проезд
        private const int GaragesFrontGap = 2;

        // От боковой стены до асфальта или тротуара
        private const int RoadGap = 3;

        private readonly Random _random;
        private readonly DistrictPlan _plan;
        private readonly RoadsPlanner _roads;
        private readonly CourtyardPlanner _courtyards;
        private readonly HouseGenerator _houses;
        private readonly ApartmentHouseGenerator _apartments;
        private readonly UtilityBuildingGenerator _utility;
        private readonly SchoolGenerator _schools;
        private readonly KindergartenGenerator _kindergartens;

        public HousePlanner(Random random, DistrictPlan plan, RoadsPlanner roads, CourtyardPlanner courtyards) {
            _random = random;
            _plan = plan;
            _roads = roads;
            _courtyards = courtyards;
            _houses = new HouseGenerator(random);
            _apartments = new ApartmentHouseGenerator(random);
            _utility = new UtilityBuildingGenerator(random);
            _schools = new SchoolGenerator(random);
            _kindergartens = new KindergartenGenerator(random);
        }

        private RectInt GetPlace(CityBuilding building) => new(Vector2Int.RoundToInt(_plan.ToLocal(building.Area.min)), building.Area.size * CityCells.TilesPerMeter);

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

        public void AddHouse(CityBuilding building) {
            RectInt place = GetPlace(building);
            (RoadLine road, Vector2 nearest) = FindRoad(place.center);
            Vector2 toRoad = nearest - place.center;
            Side street = Mathf.Abs(toRoad.y) >= Mathf.Abs(toRoad.x) ? toRoad.y < 0f ? Side.South : Side.North : toRoad.x < 0f ? Side.West : Side.East;
            for (int i = 0; i < 2 * PlansPerHouse; i++) {
                HousePlan plan = _houses.Generate(PickScheme(street, building.Storeys > 1), street == Side.North);
                Vector2Int position = new(Mathf.RoundToInt(place.center.x - plan.Size.x / 2f), street == Side.North ? place.yMax - plan.Size.y : place.yMin);
                PlacedHouse house = new() { Plan = plan, Position = position + (i < PlansPerHouse ? GetSetback(street) : Vector2Int.zero), Street = street, StreetName = road?.Name, HasCanopy = _random.Chance(0.5f) };
                if (TryFit(house)) {
                    _plan.AddHouse(house);
                    return;
                }
            }

            Debug.LogWarning($"No place for private house at {building.Area}");
        }

        // Каждый строился сам: кто ближе к улице, кто глубже на участке
        private Vector2Int GetSetback(Side street) {
            const int deepest = 7, aside = 2;
            int deep = _random.Range(0, deepest), shift = _random.Range(-aside, aside);
            return street switch { Side.South => new Vector2Int(shift, deep), Side.North => new Vector2Int(shift, -deep), Side.West => new Vector2Int(deep, shift), _ => new Vector2Int(-deep, shift) };
        }

        private static Side GetEntrances(CityBuilding building) {
            return building.Entrances == Side.North && building.Storeys <= ApartmentHouseGenerator.MaxWithoutLift ? Side.North : Side.South;
        }

        private static Side GetShops(CityBuilding building, Side entrances) => building.Shops ?? (building.Entrances != null || entrances == Side.North ? entrances.GetOpposite() : Side.South);

        // Дом встаёт там, где его нарисовал город: место выбрано вместе со всем кварталом
        public void AddApartments(CityBuilding building) {
            RectInt place = GetPlace(building);
            if (CityCells.IsEndOn(building)) {
                AddEndOnApartments(building, place);
                return;
            }

            bool isLowRise = CityCells.IsLowRise(building);
            Side entrances = GetEntrances(building);
            for (int sections = CityCells.CountSections(building); sections > 0; sections--) {
                HousePlan plan = _apartments.Generate(sections, building.Storeys, entrances, isLowRise, building.HasShop, GetShops(building, entrances));
                PlacedHouse house = new() { Plan = plan, Position = new Vector2Int(Mathf.RoundToInt(place.center.x - plan.Size.x / 2f), place.yMin), StyleNumber = building.Style, Street = entrances, StreetName = FindRoad(place.center).road?.Name };
                if (TryFit(house)) {
                    _plan.AddHouse(house);
                    return;
                }
            }

            Debug.LogWarning($"No place for apartments at {building.Area}");
        }

        // Город уже выбрал место, где здание целиком в квартале. От входа до улицы асфальт
        public void AddPublic(CityBuilding building) {
            Vector2Int position = Vector2Int.RoundToInt(_plan.ToLocal(building.Area.min));
            PlacedHouse house = new() { Plan = building.Kind == BuildingKind.School ? _schools.Generate() : _kindergartens.Generate(), Position = position, Street = Side.South, StreetName = FindRoad(_plan.ToLocal(building.Area.center)).road?.Name };
            if (!TryFit(house)) {
                Debug.LogWarning($"No place for {building.Name} at {position}");
                return;
            }

            house.Grounds = new RectInt(Vector2Int.RoundToInt(_plan.ToLocal(building.Plot.min)), building.Plot.size * CityCells.TilesPerMeter);
            _plan.AddHouse(house);
            Vector2 front = new(house.Area.center.x, house.Area.yMin - PublicGroundPlanner.DriveDistance);
            bool hasDrive = _plan.Roads.Any(r => r.IsCourt && CityCurve.IsNear(r.Points, front, CourtyardPlanner.DriveWidth / 2f));
            // Если двор проезда не дал, подъезд ищется сам
            if (!hasDrive && _courtyards.FindLane(house, Mathf.RoundToInt(front.y)) is { } drive) {
                _roads.Add(new RoadLine { Points = drive, Width = CourtyardPlanner.DriveWidth, IsDrive = true, Name = house.StreetName });
                hasDrive = true;
            }

            if (hasDrive && house.Plan.IsSchool) {
                foreach (RoadLine row in PublicGroundPlanner.CreateSquare(house)) {
                    _roads.Add(row);
                }
            }
        }

        // Дом сарая бывает в соседнем квартале: здесь такой стоял бы один посреди деревьев
        private bool HasOwner(PlacedHouse shed) {
            const int toApartments = 60;
            Vector2Int place = shed.Position;
            return _plan.Houses.Any(h => h.Plan.IsPrivate ? h.Plot.Contains(place) && h.Plot.Contains(shed.Area.max - Vector2Int.one) : h.Plan.IsApartments && (h.Area.center - place).magnitude < toApartments);
        }

        public void AddUtility(CityBuilding building) {
            const float yardWidth = 5.4f, yardDistance = 3.2f, laneWidth = 6f;
            const int laneDistance = 5;
            RectInt place = GetPlace(building);
            bool isGarages = building.Kind == BuildingKind.Garage, isSheds = building.Kind == BuildingKind.Shed;
            for (int count = isGarages ? UtilityBuildingGenerator.CountGarages(place.width) : isSheds ? UtilityBuildingGenerator.CountSheds(place.width) : 1; count > 0; count--) {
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
                List<Vector2> lane = isGarages && !isAtDrive ? _courtyards.FindLane(house, house.Area.yMin - laneDistance) : null;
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
                    _roads.Add(new RoadLine { Points = new List<Vector2> { new(house.Area.xMin + 2, y), new(house.Area.xMax - 3, y) }, Width = yardWidth, IsRough = true, IsYard = true });
                    if (lane != null) {
                        _roads.Add(new RoadLine { Points = lane, Width = laneWidth, IsRough = true, IsLane = true });
                    }
                }

                return;
            }
        }

        // Подъезды с той длинной стороны, где есть место для двора
        private void AddEndOnApartments(CityBuilding building, RectInt place) {
            // Между улицей и проездом бывает тесно: сначала от крыльца до дороги остаётся одна отмостка, потом бордюр, а в крайнем случае дом обходится без магазинов
            foreach ((int roadGap, bool hasShops) in new[] { (RoadGap, true), (ApronPlan.Depth, true), (1, true), (ApronPlan.Depth, false) }) {
                for (int sections = place.height / ApartmentSection.Length; sections > 0; sections--) {
                    if (TryAddEndOnApartments(building, place, sections, roadGap, hasShops)) {
                        return;
                    }
                }
            }

            Debug.LogWarning($"No place for end-on apartments at {building.Area}");
        }

        private bool TryAddEndOnApartments(CityBuilding building, RectInt place, int sections, int roadGap, bool hasShops) {
            const int yardWidth = 36;
            int length = ApartmentSection.GetLength(sections);
            int y = place.yMin, left = Mathf.RoundToInt(place.center.x - ApartmentSection.Depth / 2f);
            RectInt west = new(left - yardWidth, y, yardWidth, length), east = new(left + ApartmentSection.Depth, y, yardWidth, length);
            int CountTaken(RectInt yard) => yard.GetCells().Count(c => !_plan.Owns(c) || _plan.RoadCells.Contains(c) || _plan.Houses.Any(h => h.Drawn.Contains(c)));
            bool isLowRise = CityCells.IsLowRise(building);
            Side[] sides = (building.Entrances ?? building.Yard) is { } inner ? new[] { inner } : CountTaken(west) < CountTaken(east) ? new[] { Side.West, Side.East } : new[] { Side.East, Side.West };
            foreach (Side side in sides) {
                PlacedHouse house = new() { Plan = _apartments.Generate(sections, building.Storeys, side, isLowRise, hasShops && building.HasShop, GetShops(building, side)), StyleNumber = building.Style, Street = side, StreetName = FindRoad(place.center).road?.Name };
                // Дом короче настоящего, поэтому может стоять у любого из его концов
                foreach (int start in new[] { y, place.yMax - length }.Distinct()) {
                    house.Position = new Vector2Int(left, start);
                    if (TryFit(house, roadGap)) {
                        _plan.AddHouse(house);
                        return true;
                    }
                }
            }

            return false;
        }

        // Вывеской всегда к нам. Если улица позади, дорожка огибает магазин
        public void AddShop(CityBuilding building) {
            RectInt place = GetPlace(building);
            HousePlan plan = CityCells.IsSupermarket(building) ? _utility.GenerateSupermarket() : _utility.GenerateShop();
            (RoadLine road, Vector2 nearest) = FindRoad(place.center);
            Vector2 toRoad = nearest - place.center;
            Side street = Mathf.Abs(toRoad.y) >= Mathf.Abs(toRoad.x) ? toRoad.y < 0f ? Side.South : Side.North : toRoad.x < 0f ? Side.West : Side.East;
            PlacedHouse shop = new() { Plan = plan, Position = new Vector2Int(Mathf.RoundToInt(place.center.x - plan.Size.x / 2f), place.yMin), Street = plan.IsSupermarket ? Side.South : street, StreetName = road.Name };
            if (TryFit(shop)) {
                _plan.AddHouse(shop);
            } else {
                Debug.LogWarning($"No place for shop at {building.Area}");
            }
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
            // Дом с крыльцами целиком на земле своего квартала
            if (drawn.yMax > _plan.Area.yMax || !_plan.OwnsEdge(area)) {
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
            int top = house.Plan.IsApartments || house.Plan.IsPublic ? area.yMax : drawn.yMax, front = house.Plan.IsApartments || house.Plan.IsPublic ? ApartmentsFrontGap : house.Plan.Scheme == HouseScheme.Garages ? GaragesFrontGap : FrontGap;
            RectInt yard = new(area.xMin - roadGap, area.yMin - front, area.width + 2 * roadGap, top - area.yMin + front);
            return !yard.GetCells().Any(_plan.RoadCells.Contains);
        }
    }
}
