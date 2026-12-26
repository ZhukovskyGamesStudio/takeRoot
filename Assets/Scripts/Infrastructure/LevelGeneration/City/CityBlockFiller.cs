using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    // Что стоит в каждом квартале. Размеры домов — как у типовых проектов
    public class CityBlockFiller {
        // Секция пятиэтажки: 16×12 метров, на этаже четыре квартиры. У девятиэтажки — 24×14
        private const int KhrushchevkaSection = 16, KhrushchevkaDepth = 12, KhrushchevkaStoreys = 5;
        private const int PanelSection = 24, PanelDepth = 14, PanelStoreys = 9;
        private const int FlatsOnStorey = 4;
        private const float ResidentsPerFlat = 2.3f;

        // От красной линии до дома
        private const int Setback = 6;
        private const int YardWidth = 104, YardDepth = 84, YardRoad = 6;
        private const int StopsDistance = 420;

        private readonly Random _random;
        private readonly CityPlan _plan;
        private int _schools;

        public CityBlockFiller(Random random, CityPlan plan) {
            _random = random;
            _plan = plan;
        }

        // Площадь у главного перекрёстка: памятник посередине, за ним администрация, сбоку дом культуры
        public void FillSquare(RectInt area) {
            AddBlock(area, BlockKind.Square, "Площадь Ленина");
            Vector2Int plaza = new(area.width - 80, area.height - 70);
            Add(BuildingKind.Monument, area.xMin + plaza.x / 2 - 3, area.yMin + plaza.y / 2 + 10, 6, 6);
            Add(BuildingKind.Administration, area.xMin + plaza.x / 2 - 34, area.yMin + plaza.y + 14, 68, 18, 4, "Администрация");
            Add(BuildingKind.CultureHouse, area.xMin + plaza.x + 16, area.yMin + plaza.y / 2 - 28, 46, 56, 2, "Дом культуры");
            Add(BuildingKind.Office, area.xMax - 62, area.yMax - 32, 46, 16, 3, "Почта и телеграф");
        }

        public void FillPark(RectInt area) {
            int stadium = Mathf.Min(170, area.width / 2);
            RectInt sport = new(area.xMin, area.yMax - 130, stadium, 130), park = area;
            AddBlock(park, BlockKind.Park, "Городской парк");
            AddBlock(sport, BlockKind.Stadium, "Стадион");
            Add(BuildingKind.Grandstand, sport.xMin + 30, sport.yMax - 16, stadium - 60, 10);
            Add(BuildingKind.Kiosk, area.xMax - 24, area.yMin + 16, 6, 4);
            Add(BuildingKind.Kiosk, area.xMax - 24, area.yMin + 34, 6, 4);
            Add(BuildingKind.Office, area.xMin + 24, area.yMin + 24, 30, 16, 1, "Летняя эстрада");
        }

        public void FillTrade(RectInt area) {
            AddBlock(area, BlockKind.Trade, "Торговый центр");
            Add(BuildingKind.Mall, area.xMax - 96, area.yMin + 20, 84, 60, 3, "Торговый центр");
            Add(BuildingKind.Supermarket, area.xMin + 14, area.yMin + 16, 52, 32, 2, "Универмаг");
            Add(BuildingKind.Office, area.xMin + 14, area.yMax - 36, 40, 18, 2, "Кинотеатр");
        }

        public void FillMarket(RectInt area) {
            AddBlock(area, BlockKind.Trade, "Рынок");
            Add(BuildingKind.Market, area.center.x - 30, area.center.y - 16, 60, 32, 1, "Крытый рынок");
            for (int x = area.xMin + 16; x < area.xMax - 20; x += 9) {
                Add(BuildingKind.Kiosk, x, area.yMin + 18, 6, 4);
                Add(BuildingKind.Kiosk, x, area.yMin + 30, 6, 4);
            }

            Add(BuildingKind.Shop, area.xMin + 14, area.yMax - 30, 40, 16, 1, "Хозтовары");
            Add(BuildingKind.Shop, area.xMax - 54, area.yMax - 30, 40, 16, 1, "Стройматериалы");
        }

        // Вокзал в конце главной улицы, по сторонам от него склады и гаражи до самых путей
        public void FillStation(RectInt strip, int center, RectInt crossingRoad) {
            RectInt square = new(center - 90, strip.yMin, 180, strip.height);
            AddBlock(square, BlockKind.Station, "Вокзал");
            Add(BuildingKind.RailwayStation, center - 32, strip.yMin + 8, 64, 16, 2, "Вокзал");
            Add(BuildingKind.BusStation, center + 48, strip.yMin + 30, 32, 14, 1, "Автовокзал");
            for (int i = 0; i < 4; i++) {
                Add(BuildingKind.Kiosk, center - 84 + i * 9, strip.yMin + 60, 6, 4);
            }

            foreach (RectInt side in new[] { new RectInt(strip.xMin, strip.yMin, square.xMin - strip.xMin, strip.height), new RectInt(square.xMax, strip.yMin, crossingRoad.xMin - square.xMax, strip.height), new RectInt(crossingRoad.xMax + 8, strip.yMin, 420, strip.height) }) {
                for (int x = side.xMin; x + 120 < side.xMax;) {
                    int width = Mathf.Min(_random.Range(130, 210), side.xMax - x);
                    RectInt block = new(x, side.yMin, width - 8, side.height);
                    x += width;
                    if (_random.Chance(0.6f)) {
                        FillGarages(block);
                    } else {
                        AddBlock(block, BlockKind.Industry, "Склады");
                        AddRow(block, BuildingKind.Warehouse, 48, 18);
                    }
                }
            }
        }

        private void FillGarages(RectInt area) {
            AddBlock(area, BlockKind.Garages, "Гаражный кооператив");
            for (int y = area.yMin + 6; y + 12 < area.yMax; y += 20) {
                Add(BuildingKind.Garage, area.xMin + 6, y, area.width - 12, 12);
            }
        }

        public void FillIndustry(RectInt area) {
            string name = _random.Pick(new[] { "Механический завод", "Хлебозавод", "Молокозавод", "Автобаза", "Нефтебаза", "Кирпичный завод", "Мебельная фабрика", "Овощебаза", "Швейная фабрика", "Лесопилка" });
            if (_plan.Blocks.Any(b => b.Name == name)) {
                name = "Промзона";
            }

            AddBlock(area, BlockKind.Industry, name);
            RectInt inner = Shrink(area, 14);
            TryPlace(BuildingKind.BoilerHouse, inner, new Vector2Int(26, 18), 2, "Котельная");
            for (int i = 0; i < 26; i++) {
                bool isBig = i < 6;
                Vector2Int size = isBig ? new Vector2Int(_random.Range(50, 110), _random.Range(24, 42)) : new Vector2Int(_random.Range(18, 40), _random.Range(10, 18));
                TryPlace(isBig ? BuildingKind.Workshop : BuildingKind.Warehouse, inner, _random.Chance(0.7f) ? size : new Vector2Int(size.y, size.x), isBig ? 2 : 1, null, 14);
            }
        }

        public void FillHospital(RectInt area) {
            AddBlock(area, BlockKind.Hospital, "Районная больница");
            Vector2Int center = Vector2Int.RoundToInt(area.center);
            Add(BuildingKind.Hospital, center.x - 45, center.y - 10, 90, 18, 5, "Стационар");
            Add(BuildingKind.Clinic, center.x - 30, area.yMin + 14, 60, 16, 3, "Поликлиника");
            for (int i = 0; i < 5; i++) {
                TryPlace(BuildingKind.Hospital, Shrink(area, 12), new Vector2Int(_random.Range(24, 40), 14), 2, null, 16);
            }
        }

        public void FillCemetery(RectInt area) {
            AddBlock(area, BlockKind.Cemetery, "Кладбище");
            Add(BuildingKind.Church, area.xMin + 14, area.yMin + 14, 12, 10, 1, "Часовня");
        }

        // Дома в два–четыре этажа стоят по краю квартала, внутри сараи. Тут же всё, за чем ходят в центр
        public void FillOldCenter(RectInt area) {
            AddBlock(area, BlockKind.OldCenter, null);
            RectInt inner = Shrink(area, Setback);
            foreach (bool isTop in new[] { false, true }) {
                for (int x = inner.xMin; x + 28 <= inner.xMax;) {
                    int width = Mathf.Min(_random.Range(30, 48), inner.xMax - x);
                    AddOldHouse(new RectInt(x, isTop ? inner.yMax - 14 : inner.yMin, width, 14));
                    x += width + _random.Range(8, 16);
                }
            }

            foreach (bool isRight in new[] { false, true }) {
                for (int y = inner.yMin + 28; y + 58 <= inner.yMax; y += _random.Range(46, 58)) {
                    AddOldHouse(new RectInt(isRight ? inner.xMax - 14 : inner.xMin, y, 14, _random.Range(28, 36)));
                }
            }

            RectInt yard = Shrink(area, 40);
            for (int i = 0; i < 5; i++) {
                TryPlace(BuildingKind.Shed, yard, new Vector2Int(_random.Range(12, 26), 5), 1, null, 8);
            }
        }

        private void AddOldHouse(RectInt area) {
            foreach ((BuildingKind kind, string name) in new[] {
                         (BuildingKind.Police, "Полиция"), (BuildingKind.Office, "Сбербанк"), (BuildingKind.Office, "Районный суд"), (BuildingKind.Office, "Краеведческий музей"),
                         (BuildingKind.Office, "Библиотека"), (BuildingKind.Clinic, "Детская поликлиника"), (BuildingKind.FireStation, "Пожарная часть"), (BuildingKind.Office, "Редакция газеты")
                     }) {
                if (_random.Chance(0.1f) && _plan.Buildings.All(b => b.Name != name) && IsFree(area, 4)) {
                    Add(kind, area.xMin, area.yMin, area.width, area.height, 2, name);
                    return;
                }
            }

            int storeys = _random.Range(2, 4), sections = Mathf.Max(1, Mathf.Max(area.width, area.height) / 16);
            if (IsFree(area, 4)) {
                AddHouse(BuildingKind.OldHouse, area, storeys, sections * storeys * 3, 0.55f);
            }
        }

        // Дворы рядами, между рядами проезды. Школа и сады внутри, магазины с краю
        public void FillMicrodistrict(RectInt area, bool isPanel, int number, Action<int> addRoad) {
            AddBlock(area, isPanel ? BlockKind.Panel : BlockKind.Khrushchevka, $"{number}-й микрорайон");
            int rows = Mathf.Max(1, area.height / YardDepth), columns = Mathf.Max(1, area.width / YardWidth);
            List<RectInt> yards = new();
            for (int row = 0; row < rows; row++) {
                int bottom = area.yMin + area.height * row / rows, top = area.yMin + area.height * (row + 1) / rows;
                if (row > 0) {
                    addRoad(bottom - YardRoad / 2);
                }

                for (int column = 0; column < columns; column++) {
                    int left = area.xMin + area.width * column / columns, right = area.xMin + area.width * (column + 1) / columns;
                    yards.Add(Shrink(new RectInt(left, bottom, right - left, top - bottom), Setback));
                }
            }

            // Школе нужно место под спортплощадку: она занимает два двора подряд
            if (columns > 1 && _schools < 6 && yards.Count > 4) {
                int row = rows / 2, column = _random.Range(0, columns - 2);
                RectInt left = yards[row * columns + column], right = yards[row * columns + column + 1];
                yards.Remove(left);
                yards.Remove(right);
                AddSchool(new RectInt(left.xMin, left.yMin, right.xMax - left.xMin, left.height));
            }

            if (yards.Count > 3) {
                AddKindergarten(TakeYard(yards, area.center));
            }

            if (yards.Count > 5) {
                AddShops(TakeYard(yards, _plan.Center));
            }

            foreach (RectInt yard in yards) {
                FillYard(yard, isPanel);
            }
        }

        private static RectInt TakeYard(List<RectInt> yards, Vector2 near) {
            RectInt yard = yards.OrderBy(y => (y.center - near).sqrMagnitude).First();
            yards.Remove(yard);
            return yard;
        }

        private void AddSchool(RectInt plot) {
            _schools++;
            string name = $"Школа № {_schools}";
            AddBlock(plot, BlockKind.School, name);
            int x = plot.xMin + 14, y = plot.yMax - 34;
            Add(BuildingKind.School, x, y, 70, 16, 3, name);
            Add(BuildingKind.School, x + 27, y - 24, 16, 24, 2);
        }

        private void AddKindergarten(RectInt plot) {
            AddBlock(plot, BlockKind.Kindergarten, "Детский сад");
            Add(BuildingKind.Kindergarten, Mathf.RoundToInt(plot.center.x) - 20, plot.yMax - 30, 40, 16, 2, "Детский сад");
        }

        private void AddShops(RectInt plot) {
            AddBlock(plot, BlockKind.Trade, "Универсам");
            Add(BuildingKind.Supermarket, plot.xMin + 6, plot.yMax - 34, 44, 28, 1, "Универсам");
            Add(BuildingKind.Shop, plot.xMin + 60, plot.yMax - 22, 26, 14, 1, "Бытовые услуги");
            for (int i = 0; i < 3; i++) {
                Add(BuildingKind.Kiosk, plot.xMin + 8 + i * 9, plot.yMin + 6, 6, 4);
            }
        }

        private void FillYard(RectInt yard, bool isPanel) {
            int section = isPanel ? PanelSection : KhrushchevkaSection, depth = isPanel ? PanelDepth : KhrushchevkaDepth;
            int length = Mathf.Min(isPanel ? 4 : 5, yard.width / section) * section;
            bool isLeft = _random.Chance(0.5f);

            // Дом вдоль дальнего края двора всегда, торцевой закрывает двор не каждый раз
            AddBlockOfFlats(new RectInt(isLeft ? yard.xMin : yard.xMax - length, yard.yMax - depth, length, depth), isPanel);
            int side = isPanel ? 48 : Mathf.Min(48, (yard.height - depth - 20) / section * section);
            if (side >= section * 2 && _random.Chance(isPanel ? 0.35f : 0.6f)) {
                AddBlockOfFlats(new RectInt(isLeft ? yard.xMin : yard.xMax - depth, yard.yMin, depth, side), isPanel);
            }

            TryPlace(BuildingKind.Transformer, Shrink(yard, 4), new Vector2Int(6, 6), 1, null, 8);
            if (_random.Chance(0.25f)) {
                TryPlace(BuildingKind.Garage, yard, new Vector2Int(_random.Range(4, 8) * 4, 6), 1, null, 10);
            }
        }

        private void AddBlockOfFlats(RectInt area, bool isPanel) {
            int sections = Mathf.Max(area.width, area.height) / (isPanel ? PanelSection : KhrushchevkaSection);
            int storeys = isPanel ? PanelStoreys : KhrushchevkaStoreys;
            AddHouse(isPanel ? BuildingKind.PanelHouse : BuildingKind.Khrushchevka, area, storeys, sections * storeys * FlatsOnStorey, 0.2f);
        }

        private void AddHouse(BuildingKind kind, RectInt area, int storeys, int flats, float shopChance) {
            _plan.Buildings.Add(new CityBuilding {
                Area = area, Kind = kind, Storeys = storeys, Residents = Mathf.RoundToInt(flats * ResidentsPerFlat), HasShop = _random.Chance(shopChance)
            });
        }

        // Участки в два ряда, дом ближе к улице, баня и сарай в глубине огорода
        public void FillPrivate(RectInt area) {
            AddBlock(area, BlockKind.Private, null);
            int lots = Mathf.Max(1, area.width / _random.Range(20, 25)), middle = area.yMin + area.height / 2;
            for (int row = 0; row < 2; row++) {
                bool isTop = row == 1;
                for (int i = 0; i < lots; i++) {
                    int left = area.xMin + area.width * i / lots, right = area.xMin + area.width * (i + 1) / lots;
                    if (_random.Chance(0.025f)) {
                        Add(BuildingKind.Shop, left + 3, isTop ? area.yMax - 13 : area.yMin + 3, 12, 10, 1, "Продукты");
                        continue;
                    }

                    // Кто-то уехал, участок зарос
                    if (_random.Chance(0.05f)) {
                        continue;
                    }

                    int width = _random.Range(8, 11), depth = _random.Range(8, 11), setback = _random.Range(3, 6);
                    int x = left + _random.Range(2, Mathf.Max(2, right - left - width - 5));
                    _plan.Buildings.Add(new CityBuilding {
                        Area = new RectInt(x, isTop ? area.yMax - setback - depth : area.yMin + setback, width, depth),
                        Kind = BuildingKind.PrivateHouse, Storeys = _random.Chance(0.12f) ? 2 : 1, Residents = _random.Range(1, 5)
                    });
                    if (_random.Chance(0.8f)) {
                        Add(BuildingKind.Shed, right - 8, isTop ? middle + 2 : middle - 7, 6, 5);
                    }
                }
            }
        }

        // Остановки с ларьком вдоль больших улиц, заправки на въездах и церковь в старой части
        public void AddRoadside() {
            foreach (CityStreet street in _plan.Streets.Where(s => s.Kind <= StreetKind.District && Mathf.Max(s.Area.width, s.Area.height) > StopsDistance)) {
                int length = Mathf.Max(street.Area.width, street.Area.height);
                for (int along = _random.Range(120, 200); along < length - 60; along += StopsDistance) {
                    Vector2Int stop = street.IsHorizontal ? new Vector2Int(street.Area.xMin + along, street.Area.yMax - 5) : new Vector2Int(street.Area.xMax - 5, street.Area.yMin + along);
                    if (!IsPopulated(stop) || _plan.IsRiver(stop.x, stop.y) || NearRailway(stop) || _plan.Streets.Any(s => s != street && s.Area.Contains(stop))) {
                        continue;
                    }

                    Add(BuildingKind.BusStop, stop.x, stop.y, 4, 4);
                    if (_random.Chance(0.5f)) {
                        Add(BuildingKind.Kiosk, stop.x + (street.IsHorizontal ? 7 : 0), stop.y + (street.IsHorizontal ? 0 : 7), 4, 4);
                    }
                }
            }

            AddGasStations();
            AddChurch();
        }

        private void AddGasStations() {
            CityStreet horizontal = _plan.Streets[0], vertical = _plan.Streets[1];
            List<RectInt> homes = _plan.Blocks.Select(b => b.Area).ToList();
            int east = homes.Where(b => b.yMax > horizontal.Area.yMin - 60 && b.yMin < horizontal.Area.yMax + 60).Max(b => b.xMax);
            int west = homes.Where(b => b.yMax > horizontal.Area.yMin - 60 && b.yMin < horizontal.Area.yMax + 60).Min(b => b.xMin);
            int north = homes.Where(b => b.xMax > vertical.Area.xMin - 60 && b.xMin < vertical.Area.xMax + 60).Max(b => b.yMax);
            AddGasStation(new Vector2Int(east + 20, horizontal.Area.yMin - 34), Vector2Int.right);
            AddGasStation(new Vector2Int(west - 50, horizontal.Area.yMax + 14), Vector2Int.left);
            AddGasStation(new Vector2Int(vertical.Area.xMax + 14, north + 20), Vector2Int.up);
        }

        private void AddGasStation(Vector2Int position, Vector2Int direction) {
            RectInt area = _plan.FindFree(new RectInt(position, new Vector2Int(30, 20)), direction);
            Add(BuildingKind.GasStation, area.xMin, area.yMin, area.width, area.height, 1, "Заправка");
        }

        // Церковь старше города: стоит у реки, на месте нескольких участков
        private void AddChurch() {
            CityBlock block = _plan.Blocks.Where(b => b.Kind == BlockKind.Private).OrderBy(b => Mathf.Abs(b.Area.center.x - _plan.RiverCenters[(int)b.Area.center.y]) + (b.Area.center - _plan.Center).magnitude * 0.3f).First();
            RectInt yard = new(block.Area.xMin, block.Area.yMin, Mathf.Min(70, block.Area.width), block.Area.height);
            _plan.Buildings.RemoveAll(b => b.Area.Overlaps(yard));
            Add(BuildingKind.Church, Mathf.RoundToInt(yard.center.x) - 14, Mathf.RoundToInt(yard.center.y) - 8, 28, 16, 2, "Церковь");
        }

        private bool NearRailway(Vector2Int point) => point.y > _plan.Railway.yMin - 20 && point.y < _plan.Railway.yMax + 20;

        private bool IsPopulated(Vector2Int point) {
            RectInt around = new(point - Vector2Int.one * 60, Vector2Int.one * 120);
            return _plan.Blocks.Any(b => b.Kind != BlockKind.Cemetery && b.Area.Overlaps(around));
        }

        private void AddRow(RectInt area, BuildingKind kind, int width, int depth) {
            for (int y = area.yMin + 10; y + depth < area.yMax; y += depth + 16) {
                for (int x = area.xMin + 8; x + width < area.xMax; x += width + 14) {
                    Add(kind, x, y, width, depth);
                }
            }
        }

        private void TryPlace(BuildingKind kind, RectInt area, Vector2Int size, int storeys, string name, int gap = 10) {
            const int attempts = 20;
            for (int i = 0; i < attempts && size.x < area.width && size.y < area.height; i++) {
                RectInt place = new(_random.Range(area.xMin, area.xMax - size.x), _random.Range(area.yMin, area.yMax - size.y), size.x, size.y);
                if (IsFree(place, gap)) {
                    Add(kind, place.xMin, place.yMin, size.x, size.y, storeys, name);
                    return;
                }
            }
        }

        private bool IsFree(RectInt area, int gap) {
            RectInt around = Shrink(area, -gap);
            return !_plan.Buildings.Any(b => b.Area.Overlaps(around));
        }

        private void AddBlock(RectInt area, BlockKind kind, string name) {
            _plan.Blocks.Add(new CityBlock { Area = area, Kind = kind, Name = name });
        }

        private void Add(BuildingKind kind, float x, float y, int width, int depth, int storeys = 1, string name = null) {
            _plan.Buildings.Add(new CityBuilding { Kind = kind, Area = new RectInt(Mathf.RoundToInt(x), Mathf.RoundToInt(y), width, depth), Storeys = storeys, Name = name });
        }

        private static RectInt Shrink(RectInt area, int by) => new(area.xMin + by, area.yMin + by, area.width - 2 * by, area.height - 2 * by);
    }
}
