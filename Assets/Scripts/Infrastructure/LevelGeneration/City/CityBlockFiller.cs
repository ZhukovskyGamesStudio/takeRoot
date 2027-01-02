using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    // Что стоит в каждом квартале. Размеры домов — средние по настоящим городам
    public class CityBlockFiller {
        private const GroundFlags Blockers = GroundFlags.Water | GroundFlags.Shore | GroundFlags.Track | GroundFlags.Street | GroundFlags.Reserved | GroundFlags.Building;

        // Секция — подъезд с четырьмя квартирами на этаже
        private const int SectionLength = 18, FlatsOnStorey = 4;
        private const float ResidentsPerFlat = 1.5f;
        private const int PeoplePerSchool = 2700, PeoplePerKindergarten = 1800;
        private const int MinSchools = 8;
        private static readonly Vector2Int SchoolPlot = new(104, 88), KindergartenPlot = new(72, 60);
        private const float StopsDistance = 420f;

        // В Жуковском супермаркет приходится на две тысячи жителей
        private const float SupermarketHectares = 9.5f, SupermarketDistance = 190f;

        // Улица почти ровно вдоль стены
        private const float MinFacing = 0.95f;

        // Проезд посередине, по сторонам от него машины
        private static readonly Vector2Int BigParkingLot = new(36, 18);

        private static readonly string[] Factories = { "Механический завод", "Хлебозавод", "Молокозавод", "Автобаза", "Нефтебаза", "Кирпичный завод", "Мебельная фабрика", "Овощебаза", "Швейная фабрика", "Лесопилка" };

        private static readonly (BuildingKind kind, string name)[] CentralOffices = {
            (BuildingKind.Police, "Полиция"), (BuildingKind.Office, "Сбербанк"), (BuildingKind.Office, "Районный суд"), (BuildingKind.Office, "Краеведческий музей"), (BuildingKind.Office, "Библиотека"),
            (BuildingKind.Clinic, "Детская поликлиника"), (BuildingKind.FireStation, "Пожарная часть"), (BuildingKind.Office, "Редакция газеты"), (BuildingKind.Office, "Военкомат"), (BuildingKind.Shop, "Аптека")
        };

        private readonly Random _random;
        private readonly CityPlan _plan;
        private readonly Queue<(BuildingKind kind, string name)> _offices = new(CentralOffices);
        private int _schools, _kindergartens, _apartmentPeople, _privateRegions;

        // Город кварталами о клетках карты не знает, и отступать от их границ незачем
        private readonly bool _hasBlocks;

        public CityBlockFiller(Random random, CityPlan plan, bool hasBlocks = false) {
            _hasBlocks = hasBlocks;
            _random = random;
            _plan = plan;
        }

        public RectInt? FindPlace(Vector2Int size, Vector2 near, float reach, int region, bool isInRegion = true, Func<RectInt, bool> isSuitable = null) {
            const int step = 12;
            int steps = Mathf.CeilToInt(reach / step);
            for (int ring = 0; ring <= steps; ring++) {
                RectInt? best = null;
                float bestDistance = float.MaxValue;
                for (int x = -ring; x <= ring; x++) {
                    for (int y = -ring; y <= ring; y += Mathf.Abs(x) == ring || ring == 0 ? 1 : ring * 2) {
                        Vector2 center = near + new Vector2(x, y) * step;
                        RectInt place = new(Mathf.RoundToInt(center.x) - size.x / 2, Mathf.RoundToInt(center.y) - size.y / 2, size.x, size.y);
                        float distance = (center - near).sqrMagnitude;
                        if (distance < bestDistance && (!isInRegion || _plan.Ground.GetRegion(center) > 0) && IsFree(place, 4, region) && isSuitable?.Invoke(place) != false) {
                            best = place;
                            bestDistance = distance;
                        }
                    }
                }

                if (best.HasValue) {
                    return best;
                }
            }

            return null;
        }

        public void Reserve(RectInt area, BlockKind kind, string name) {
            _plan.Ground.DrawRect(area, GroundFlags.Reserved, kind);
            _plan.Plots.Add(area);
            if (name != null) {
                AddPlace(area.center, kind, name);
            }
        }

        // Памятник посередине, за ним администрация, сбоку дом культуры
        public void FillSquare(RectInt area) {
            Add(BuildingKind.Administration, area.center.x - 40, area.yMax - 20, 60, 16, 4, "Администрация");
            Add(BuildingKind.CultureHouse, area.xMax - 34, area.center.y - 34, 28, 48, 2, "Дом культуры");
            Add(BuildingKind.Monument, area.center.x - 13, area.center.y - 8, 6, 6);
            Add(BuildingKind.Parking, area.xMin + 6, area.yMin + 6, 40, 16);
        }

        public void FillTrade(RectInt area) {
            Add(BuildingKind.Mall, area.xMax - 80, area.yMax - 58, 74, 52, 3, "Торговый центр");
            Add(BuildingKind.Supermarket, area.xMin + 6, area.yMax - 40, 38, 28, 2, "Универмаг");
            Add(BuildingKind.Parking, area.xMin + 6, area.yMin + 6, 116, 34);
        }

        public void FillMarket(RectInt area) {
            Add(BuildingKind.Market, area.center.x - 26, area.yMax - 34, 52, 28, 1, "Крытый рынок");
            for (int y = area.yMin + 6; y + 4 < area.yMax - 40; y += 12) {
                AddRow(BuildingKind.Kiosk, area.xMin + 8, area.xMax - 8, y, new Vector2Int(6, 4), 3);
            }
        }

        public void FillPark(RectInt area) {
            Add(BuildingKind.Office, area.center.x - 14, area.center.y + 30, 28, 14, 1, "Летняя эстрада");
            Add(BuildingKind.Monument, area.center.x - 3, area.center.y - 30, 6, 6);
            Add(BuildingKind.Kiosk, area.xMin + 12, area.yMin + 10, 6, 4);
        }

        public void FillStadium(RectInt area) {
            Add(BuildingKind.Grandstand, area.xMin + 40, area.yMax - 14, area.width - 80, 10);
        }

        public void FillHospital(RectInt area) {
            Add(BuildingKind.Hospital, area.center.x - 40, area.center.y - 8, 80, 16, 5, "Стационар");
            Add(BuildingKind.Clinic, area.center.x - 30, area.yMin + 8, 60, 16, 3, "Поликлиника");
            for (int i = 0; i < 5; i++) {
                TryPack(BuildingKind.Hospital, area, new Vector2Int(_random.Range(24, 40), 14), 2, 12);
            }
        }

        public void FillStation(RectInt area) {
            Add(BuildingKind.RailwayStation, area.center.x - 28, area.center.y + 4, 56, 15, 2, "Вокзал");
            Add(BuildingKind.BusStation, area.xMin + 6, area.yMin + 8, 30, 13, 1, "Автовокзал");
            Add(BuildingKind.Parking, area.xMax - 48, area.yMin + 6, 40, 16);
            AddRow(BuildingKind.Kiosk, area.xMin + 44, area.xMax - 52, area.yMin + 8, new Vector2Int(6, 4), 3);
        }

        // Поезда останавливаются на станции, а электрички ещё и на платформах в пределах города
        public void AddPlatforms(List<Vector2> railway, Vector2 station) {
            float along = CityCurve.GetNearest(railway, station).along;
            int kilometer = _random.Range(60, 900), stops = _random.Range(1, 2);
            for (int i = 0; i <= stops; i++) {
                float shift = i == 0 ? 0f : (i == 1 ? 1 : -1) * _random.Range(1500f, 2100f);
                Vector2 point = default;
                RectInt area = default;
                // Не на переезде и не на мосту
                for (int attempt = 0; attempt < 12; attempt++) {
                    (point, area) = GetPlatform(railway, along + shift + attempt * 25f);
                    if (_plan.Ground.IsFree(area, GroundFlags.Street | GroundFlags.Water)) {
                        break;
                    }
                }

                Add(BuildingKind.Platform, area.xMin, area.yMin, area.width, area.height);
                if (i > 0) {
                    AddPlace(point, BlockKind.Station, $"Платформа {kilometer + Mathf.RoundToInt(shift / 1000f)} км");
                }
            }
        }

        private static (Vector2, RectInt) GetPlatform(List<Vector2> railway, float along) {
            (Vector2 point, Vector2 direction) = CityCurve.GetPoint(railway, along);
            Vector2Int size = Mathf.Abs(direction.x) > Mathf.Abs(direction.y) ? new Vector2Int(60, 4) : new Vector2Int(4, 60);
            Vector2 corner = point + Vector2.Perpendicular(direction) * 3f - (Vector2)size / 2f;
            return (point, new RectInt(Vector2Int.RoundToInt(corner), size));
        }

        public void FillGarages(RectInt area) {
            for (int y = area.yMin + 2; y + 6 <= area.yMax; y += 14) {
                AddGarages(new RectInt(area.xMin + 2, y, area.width - 4, 6));
            }
        }

        // Ряд на границе клеток карты прерван проходом, а лежащий на ней поперёк чуть отодвинут
        private void AddGarages(RectInt row) {
            const int box = 4, fewest = 3, maxMove = 4;
            if (_hasBlocks) {
                Add(BuildingKind.Garage, row.xMin, row.yMin, row.width / box * box, row.height);
                return;
            }

            int shift = CityCellFitter.GetShift(row, CityCells.GetOverhang(1)).y;
            if (Mathf.Abs(shift) > maxMove) {
                return;
            }

            row.y += shift;
            foreach (RectInt part in CityCellFitter.Split(row, box, 0, fewest)) {
                Add(BuildingKind.Garage, part.xMin, part.yMin, part.width, part.height);
            }
        }

        public void FillGasStation(RectInt area) {
            Add(BuildingKind.GasStation, area.center.x - 13, area.center.y - 8, 26, 16, 1, "Заправка");
        }

        public void FillCemetery(RectInt area) {
            Add(BuildingKind.Church, area.xMin + 14, area.yMin + 14, 12, 10, 1, "Часовня");
        }

        public void FillIndustry(CityRegion region) {
            _plan.Ground.SetBlock(region, BlockKind.Industry);
            string name = _random.Pick(Factories);
            if (region.Hectares > 6f && _plan.Places.All(p => p.Name != name)) {
                AddPlace(region.Center, BlockKind.Industry, name);
            }

            RectInt bounds = GetBounds(region);
            TryPack(BuildingKind.BoilerHouse, bounds, new Vector2Int(26, 18), 2, 10, region.Id);
            for (int i = 0; i < region.Hectares * 2.2f; i++) {
                bool isBig = i < region.Hectares * 0.6f;
                Vector2Int size = isBig ? new Vector2Int(_random.Range(50, 110), _random.Range(20, 42)) : new Vector2Int(_random.Range(18, 40), _random.Range(10, 18));
                TryPack(isBig ? BuildingKind.Workshop : BuildingKind.Warehouse, bounds, _random.Chance(0.6f) ? size : new Vector2Int(size.y, size.x), isBig ? 2 : 1, 12, region.Id);
            }
        }

        // Место под школу, сад и магазин отводится до домов
        public void FillApartments(CityRegion region, BlockKind block, string name) {
            _plan.Ground.SetBlock(region, block);
            if (name != null) {
                AddPlace(region.Center, block, name);
            }

            AddPublicPlots(region);
            int drives = _plan.Drives.Count;
            foreach (CourtHouse house in new CityCourtPlanner(_random, _plan, region, block, () => ChooseStoreys(block)).Plan()) {
                AddHouse(house, block);
            }

            RectInt bounds = GetBounds(region);
            for (int i = 0; i < region.Hectares; i++) {
                TryPackTransformer(bounds, region.Id);
            }

            new CityLotPlanner(_random, _plan, region, _plan.Drives.Skip(drives).ToList()).Fill();
        }

        private int ChooseStoreys(BlockKind block) => block switch {
            BlockKind.OldCenter => PickStoreys((2, 20), (3, 20), (4, 18), (5, 14), (9, 28)),
            BlockKind.LowRise => PickStoreys((2, 50), (3, 20), (4, 10), (5, 20)),
            BlockKind.Panel => PickStoreys((9, 90), (5, 10)),
            _ => PickStoreys((9, 95), (5, 2), (4, 3))
        };

        private int PickStoreys(params (int storeys, int weight)[] variants) {
            int roll = _random.Range(0, variants.Sum(v => v.weight) - 1);
            foreach ((int storeys, int weight) in variants) {
                if (roll < weight) {
                    return storeys;
                }

                roll -= weight;
            }

            return variants[0].storeys;
        }

        private void AddHouse(CourtHouse house, BlockKind block) {
            (RectInt area, int storeys) = (house.Area, house.Storeys);
            if (block == BlockKind.OldCenter && _offices.Count > 0 && storeys < 5 && _random.Chance(0.2f)) {
                (BuildingKind office, string name) = _offices.Dequeue();
                Add(office, area.xMin, area.yMin, area.width, area.height, 2, name);
                return;
            }

            int sections = Mathf.Max(1, Mathf.RoundToInt(Mathf.Max(area.width, area.height) / (float)SectionLength));
            int residents = Mathf.RoundToInt(sections * storeys * FlatsOnStorey * ResidentsPerFlat);
            _apartmentPeople += residents;
            CityBuilding building = Add(storeys >= 9 ? BuildingKind.PanelHouse : storeys == 5 ? BuildingKind.Khrushchevka : BuildingKind.LowRise, area.xMin, area.yMin, area.width, area.height, storeys);
            building.Residents = residents;
            building.Yard = house.Yard;
            building.Style = house.Style;
            building.HasShop = house.IsAtStreet ? _random.Chance(block == BlockKind.OldCenter ? 0.7f : 0.4f) : house.Yard.HasValue && _random.Chance(0.1f);
        }

        private void AddPublicPlots(CityRegion region) {
            if (_kindergartens * PeoplePerKindergarten <= _apartmentPeople && TryAddPublic(region, KindergartenPlot, BuildingKind.Kindergarten, BlockKind.Kindergarten, KindergartenGenerator.Size, 2, "Детский сад")) {
                _kindergartens++;
            }

            if (_schools * PeoplePerSchool <= _apartmentPeople) {
                AddSchool(region);
            }

            for (float left = region.Hectares; left > SupermarketHectares / 2f; left -= SupermarketHectares) {
                AddSupermarket(region);
            }
        }

        // Здание в глубине участка, перед ним стоянка, а сразу за ней улица
        private void AddSupermarket(CityRegion region) {
            const int behind = 7, walkway = 7, toStreet = 18;
            Vector2Int size = UtilityBuildingGenerator.SupermarketSize / CityCells.TilesPerMeter, plot = new(BigParkingLot.x + 6, behind + size.y + walkway + BigParkingLot.y + 3);
            bool IsAtStreet(RectInt place) => Enumerable.Range(1, toStreet).Any(i => _plan.Ground.Has(new Vector2(place.center.x, place.yMin - i), GroundFlags.Street));
            bool IsFarFromOthers(RectInt place) => _plan.Buildings.All(b => b.Kind != BuildingKind.Supermarket || Vector2.Distance(b.Area.center, place.center) > SupermarketDistance);
            if (FindPlace(plot, region.Center, 330f, region.Id, true, p => CityCells.IsInOneCell(p) && IsAtStreet(p) && IsFarFromOthers(p)) is not { } found) {
                return;
            }

            Reserve(found, BlockKind.Supermarket, null);
            Add(BuildingKind.Supermarket, found.xMin + (found.width - size.x) / 2, found.yMax - behind - size.y, size.x, size.y, 1, "Супермаркет");
            Add(BuildingKind.Parking, found.xMin + (found.width - BigParkingLot.x) / 2, found.yMin + 3, BigParkingLot.x, BigParkingLot.y);
        }

        private void AddSchool(CityRegion region) {
            if (TryAddPublic(region, SchoolPlot, BuildingKind.School, BlockKind.School, SchoolGenerator.Size, 3, $"Школа № {_schools + 1}")) {
                _schools++;
            }
        }

        // Здание у дальнего края участка и целиком в одной клетке города, а если получится, то и весь участок
        private bool TryAddPublic(CityRegion region, Vector2Int plotSize, BuildingKind kind, BlockKind block, Vector2Int tiles, int storeys, string name) {
            const int behind = 5, front = 24;
            Vector2Int size = new(Mathf.CeilToInt(tiles.x / (float)CityCells.TilesPerMeter), Mathf.CeilToInt(tiles.y / (float)CityCells.TilesPerMeter));
            RectInt GetBuilding(RectInt plot) => new(plot.xMin + (plot.width - size.x) / 2, plot.yMax - behind - size.y, size.x, size.y);
            bool IsBuildingInCell(RectInt plot) {
                RectInt building = GetBuilding(plot);
                return CityCells.IsInOneCell(new RectInt(building.xMin - behind, building.yMin - front, building.width + 2 * behind, building.height + front + CityCells.GetOverhang(storeys)));
            }

            RectInt? place = FindPlace(plotSize, region.Center, 330f, region.Id, true, p => _hasBlocks || CityCells.IsInOneCell(p) && IsBuildingInCell(p)) ?? FindPlace(plotSize, region.Center, 330f, region.Id, true, IsBuildingInCell);
            if (place is not { } found) {
                return false;
            }

            Reserve(found, block, null);
            RectInt area = GetBuilding(found);
            Add(kind, area.xMin, area.yMin, area.width, area.height, storeys, name).Plot = found;
            return true;
        }

        // До улиц: потом в квартале уже не найдётся места под стадион
        public void ReservePrivateSchool(CityRegion region) {
            if (_schools < MinSchools && ++_privateRegions % 3 == 0) {
                AddSchool(region);
            }
        }

        // Там, где кончаются многоэтажки, частные дома начинаются не сразу: вперемешку стоят малоэтажки, магазины и гаражи
        private void FillBorder(CityRegion region, List<CityStreet> streets) {
            const float step = 21f, chance = 0.6f, minReach = 45f, maxReach = 110f, toWalk = 8f, toRoad = 6f, shopDistance = 90f;
            foreach (CityStreet street in streets.Where(s => s.Kind != StreetKind.Main && !s.IsDirt)) {
                foreach (int side in new[] { -1, 1 }) {
                    float length = CityCurve.GetLength(street.Points), reach = _random.Range(minReach, maxReach);
                    for (float along = step; along < length - step; along += step) {
                        (Vector2 point, Vector2 direction) = CityCurve.GetPoint(street.Points, along);
                        Vector2 normal = Vector2.Perpendicular(direction) * side;
                        if (!IsBesideApartments(point, reach) || !_random.Chance(chance)) {
                            continue;
                        }

                        float setback = street.IsRural ? toRoad : toWalk;
                        int roll = _random.Range(0, 9);
                        // Двери и ворота всегда к нам, поэтому лицом к улице встаёт только то, что над ней
                        if (normal.y > MinFacing && roll < 3) {
                            RectInt shop = GetPlaceAlong(point, normal, street.Width, CityLotPlanner.ShopSize, setback);
                            if (IsWhole(shop, 1, region) && !_plan.Buildings.Any(b => b.Kind is BuildingKind.Shop or BuildingKind.Supermarket && Vector2.Distance(b.Area.center, shop.center) < shopDistance)) {
                                Add(BuildingKind.Shop, shop.xMin, shop.yMin, shop.width, shop.height, 1, "Продукты");
                            }
                        } else if (normal.y > MinFacing && roll < 6 && street.IsRural) {
                            RectInt garages = GetPlaceAlong(point, normal, street.Width, new Vector2Int(_random.Range(6, 10) * 4, 6), 3f);
                            if (IsWhole(garages, 1, region)) {
                                Add(BuildingKind.Garage, garages.xMin, garages.yMin, garages.width, garages.height);
                            }
                        } else {
                            AddBorderHouse(region, point, normal, street.Width, setback);
                        }
                    }
                }
            }
        }

        private void AddBorderHouse(CityRegion region, Vector2 point, Vector2 normal, float streetWidth, float setback) {
            const int unit = 17, endOnUnit = 25, depth = 14, styles = 60;
            bool isEndOn = Mathf.Abs(normal.x) > MinFacing;
            // Многоэтажки бывают только в своих кварталах
            if (_hasBlocks || !isEndOn && normal.y < MinFacing) {
                return;
            }

            int storeys = _random.Chance(0.7f) ? 2 : 3;
            Vector2Int size = isEndOn ? new Vector2Int(depth, endOnUnit * _random.Range(1, 2) + 1) : new Vector2Int(unit * _random.Range(2, 3) + 1, depth);
            RectInt area = GetPlaceAlong(point, normal, streetWidth, size, setback);
            if (IsWhole(area, storeys, region)) {
                AddHouse(new CourtHouse { Area = area, Storeys = storeys, Style = _random.Range(0, styles - 1), Yard = !isEndOn ? null : normal.x > 0f ? Side.West : Side.East, IsAtStreet = true }, BlockKind.LowRise);
            }
        }

        // Крыша малоэтажки нарисована поверх земли за ней: крыльцо частного дома туда не ставят
        private bool IsBehindBorderHouse(RectInt area) {
            const int porch = 5;
            return _plan.Buildings.Any(b => CityCells.IsApartments(b) && new RectInt(b.Area.xMin, b.Area.yMin, b.Area.width, b.Area.height + CityCells.GetOverhang(b.Storeys) + porch).Overlaps(area));
        }

        private bool IsWhole(RectInt area, int storeys, CityRegion region) => IsFree(area, 4, region.Id) && (_hasBlocks || CityCells.IsInOneCell(new RectInt(area.xMin - 2, area.yMin - 2, area.width + 4, area.height + 4 + CityCells.GetOverhang(storeys))));

        private bool IsBesideApartments(Vector2 point, float reach) => Enumerable.Range(0, 16).Any(i => {
            float angle = i / 2 * 0.785f, distance = i % 2 == 0 ? reach : reach / 2f;
            return _plan.Ground.GetBlock(point + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance) is BlockKind.OldCenter or BlockKind.LowRise or BlockKind.Khrushchevka or BlockKind.Panel;
        });

        // Дом у улицы, сарай или баня в глубине огорода
        public void FillPrivate(CityRegion region, List<CityStreet> streets) {
            _plan.Ground.SetBlock(region, BlockKind.Private);
            List<CityStreet> all = streets.Concat(_plan.Streets.Where(s => s.Kind <= StreetKind.District && IsNear(s, region))).ToList();
            FillBorder(region, all);
            foreach (CityStreet street in all) {
                foreach (int side in new[] { -1, 1 }) {
                    float length = CityCurve.GetLength(street.Points);
                    for (float along = _random.Range(12f, 20f); along < length - 6f; along += _random.Range(19f, 27f)) {
                        // Кто-то уехал, участок зарос
                        if (_random.Chance(0.08f)) {
                            continue;
                        }

                        (Vector2 point, Vector2 direction) = CityCurve.GetPoint(street.Points, along);
                        Vector2 normal = Vector2.Perpendicular(direction) * side;
                        RectInt area = GetPlaceAlong(point, normal, street.Width, new Vector2Int(_random.Range(8, 13), _random.Range(8, 12)), _random.Range(5f, 12f));
                        // Участок на границе клеток карты: дом отходит от неё в глубину или вбок
                        const int maxMove = 9;
                        bool isHigh = _random.Chance(0.12f);
                        Vector2Int shift = _hasBlocks ? Vector2Int.zero : CityCellFitter.GetShift(area, CityCells.GetOverhang(isHigh ? 2 : 1));
                        area.position += shift;
                        if (Mathf.Max(Mathf.Abs(shift.x), Mathf.Abs(shift.y)) > maxMove || !IsFree(area, 4, region.Id) || IsBehindBorderHouse(area)) {
                            continue;
                        }

                        if (_random.Chance(0.005f)) {
                            Add(BuildingKind.Shop, area.xMin, area.yMin, area.width, area.height, 1, "Продукты");
                            continue;
                        }

                        CityBuilding house = Add(BuildingKind.PrivateHouse, area.xMin, area.yMin, area.width, area.height, isHigh ? 2 : 1);
                        house.Residents = _random.Range(1, 3);
                        RectInt shed = GetPlaceAlong(point + direction * _random.Range(-6f, 6f), normal, street.Width, new Vector2Int(6, 5), 26f);
                        if (_random.Chance(0.8f) && IsFree(shed, 2, region.Id) && (_hasBlocks || CityCells.IsInOneCell(shed) && CityCells.GetCell(shed.center) == CityCells.GetCell(area.center))) {
                            Add(BuildingKind.Shed, shed.xMin, shed.yMin, shed.width, shed.height);
                        }
                    }
                }
            }
        }

        // Остановки с ларьком вдоль больших улиц и церковь: она старше города и стоит у реки
        public void AddRoadside() {
            foreach (CityStreet street in _plan.Streets.Where(s => s.Kind <= StreetKind.District).ToList()) {
                float length = CityCurve.GetLength(street.Points);
                for (float along = _random.Range(90f, 200f); along < length - 60f; along += StopsDistance * _random.Range(0.8f, 1.2f)) {
                    (Vector2 point, Vector2 direction) = CityCurve.GetPoint(street.Points, along);
                    Vector2 normal = Vector2.Perpendicular(direction), stop = point + normal * (street.Width / 2f - 3f);
                    bool isLived = Enumerable.Range(0, 8).Any(i => _plan.Ground.GetBlock(point + new Vector2(Mathf.Cos(i * 0.785f), Mathf.Sin(i * 0.785f)) * 45f) is not (BlockKind.Field or BlockKind.Cemetery));
                    if (!isLived || !IsClear(stop)) {
                        continue;
                    }

                    Add(BuildingKind.BusStop, stop.x - 2, stop.y - 1, 4, 3);
                    foreach ((float shift, float chance) in new[] { (9f, 0.7f), (-14f, 0.4f) }) {
                        Vector2 kiosk = stop + direction * shift;
                        if (_random.Chance(chance) && IsClear(kiosk)) {
                            Add(BuildingKind.Kiosk, kiosk.x - 2, kiosk.y - 1, 4, 3);
                        }
                    }
                }
            }

            AddChurch();
            // Улицы провели позже гаражей
            _plan.Buildings.RemoveAll(b => b.Kind == BuildingKind.Garage && !_plan.Ground.IsFree(b.Area, GroundFlags.Street));
        }

        private bool IsClear(Vector2 point) => _plan.Ground.IsFree(new RectInt(Mathf.RoundToInt(point.x) - 4, Mathf.RoundToInt(point.y) - 3, 8, 6), GroundFlags.Water | GroundFlags.Track | GroundFlags.Building);

        private void AddChurch() {
            List<Vector2> river = _plan.Water[0].Points;
            CityBuilding old = _plan.Buildings.Where(b => b.Kind == BuildingKind.PrivateHouse && _plan.Ground.IsFree(GetChurch(b), GroundFlags.Street))
                .OrderBy(b => CityCurve.GetNearest(river, b.Area.center).distance + Vector2.Distance(b.Area.center, _plan.Center) * 0.4f).FirstOrDefault();
            if (old == null) {
                return;
            }

            // На месте нескольких участков
            Vector2 center = old.Area.center;
            RectInt yard = new(Mathf.RoundToInt(center.x) - 26, Mathf.RoundToInt(center.y) - 9, 52, 18);
            _plan.Buildings.RemoveAll(b => b.Kind is BuildingKind.PrivateHouse or BuildingKind.Shed && b.Area.Overlaps(yard));
            RectInt church = GetChurch(old);
            Add(BuildingKind.Church, church.xMin, church.yMin, church.width, church.height, 2, "Церковь");
        }

        private static RectInt GetChurch(CityBuilding house) => new(house.Area.xMin - 4, house.Area.yMin, 18, house.Area.height);

        // Дом вплотную к отступу от улицы, как бы она ни шла
        private static RectInt GetPlaceAlong(Vector2 point, Vector2 normal, float streetWidth, Vector2Int size, float setback) {
            float reach = Mathf.Abs(normal.x) * size.x / 2f + Mathf.Abs(normal.y) * size.y / 2f;
            Vector2 center = point + normal * (streetWidth / 2f + setback + reach);
            return new RectInt(Mathf.RoundToInt(center.x - size.x / 2f), Mathf.RoundToInt(center.y - size.y / 2f), size.x, size.y);
        }

        private static bool IsNear(CityStreet street, CityRegion region) {
            const float reach = 30f;
            (Vector2 min, Vector2 max) = CityCurve.GetBounds(street.Points);
            return min.x < region.Max.x + reach && max.x > region.Min.x - reach && min.y < region.Max.y + reach && max.y > region.Min.y - reach;
        }

        private static RectInt GetBounds(CityRegion region) {
            Vector2Int min = Vector2Int.FloorToInt(region.Min), max = Vector2Int.CeilToInt(region.Max);
            return new RectInt(min, max - min);
        }

        private void AddRow(BuildingKind kind, int from, int to, int y, Vector2Int size, int gap) {
            for (int x = from; x + size.x <= to; x += size.x + gap) {
                Add(kind, x, y, size.x, size.y);
            }
        }

        private void TryPack(BuildingKind kind, RectInt area, Vector2Int size, int storeys, int gap, int region = 0) {
            RectInt? place = FindRandomPlace(area, size, Vector2Int.one * gap, region);
            if (place.HasValue) {
                Add(kind, place.Value.xMin, place.Value.yMin, size.x, size.y, storeys);
            }
        }

        // Одна будка питает весь двор
        private void TryPackTransformer(RectInt area, int region) {
            const float distance = 80f;
            const int toDrive = 9;
            RectInt? place = FindRandomPlace(area, new Vector2Int(6, 6), Vector2Int.one * 4, region);
            // Электрики подъезжают к самым дверям
            if (place is { } found && Enumerable.Range(1, toDrive).Any(i => _plan.Ground.Has(new Vector2(found.center.x, found.yMin - i), GroundFlags.Street)) && !_plan.Buildings.Any(b => b.Kind == BuildingKind.Transformer && Vector2.Distance(b.Area.center, found.center) < distance)) {
                Add(BuildingKind.Transformer, found.xMin, found.yMin, found.width, found.height);
            }
        }

        private RectInt? FindRandomPlace(RectInt area, Vector2Int size, Vector2Int gap, int region) {
            const int attempts = 20;
            for (int i = 0; i < attempts && size.x < area.width && size.y < area.height; i++) {
                RectInt place = new(_random.Range(area.xMin, area.xMax - size.x), _random.Range(area.yMin, area.yMax - size.y), size.x, size.y);
                // Внутри отведённого участка он сам себе не помеха
                if (region > 0 ? _plan.Ground.IsFree(Expand(place, gap), Blockers, region) : _plan.Ground.IsFree(Expand(place, gap), Blockers & ~GroundFlags.Reserved)) {
                    return place;
                }
            }

            return null;
        }

        private bool IsFree(RectInt area, int gap, int region) => _plan.Ground.IsFree(Expand(area, gap), Blockers, region);

        private void AddPlace(Vector2 position, BlockKind kind, string name) {
            _plan.Places.Add(new CityPlace { Position = position, Kind = kind, Name = name });
        }

        private CityBuilding Add(BuildingKind kind, float x, float y, int width, int height, int storeys = 1, string name = null) {
            CityBuilding building = new() { Kind = kind, Area = new RectInt(Mathf.RoundToInt(x), Mathf.RoundToInt(y), width, height), Storeys = storeys, Name = name };
            _plan.Buildings.Add(building);
            _plan.Ground.DrawRect(building.Area, GroundFlags.Building);
            return building;
        }

        private static RectInt Expand(RectInt area, int by) => Expand(area, Vector2Int.one * by);

        private static RectInt Expand(RectInt area, Vector2Int by) => new(area.position - by, area.size + 2 * by);
    }
}
