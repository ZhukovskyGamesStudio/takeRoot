using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Город поделён на клетки: в одну из них приходят игроки. Координаты города в метрах, в одном метре две клетки игры
    public static class CityCells {
        public const int Size = 150;
        public const int TilesPerMeter = 2;
        private const int MinHouses = 4;

        // За дальним краем дома с крышей остаётся ещё столько метров
        private const int OverhangGap = 3;

        // Выше этого дом уже строят как пятиэтажку
        private const int MaxLowRiseStoreys = 3;

        // Что умеем строить. Остановки, гаражи и прочую мелочь пропускаем: без них двор остаётся двором
        private static readonly HashSet<BuildingKind> Supported = new() { BuildingKind.PrivateHouse, BuildingKind.Shed, BuildingKind.Garage, BuildingKind.Transformer, BuildingKind.Shop, BuildingKind.Parking, BuildingKind.BusStop, BuildingKind.Kiosk, BuildingKind.School, BuildingKind.Kindergarten, BuildingKind.Supermarket, BuildingKind.HeatPoint, BuildingKind.TransformerKiosk, BuildingKind.GasCabinet };

        // Больше такого куска дома с подъездами на краю клетки заметно, что её не хватает
        private const int MaxCutLength = 25;

        public static Vector2Int GetCell(Vector2 point) => new(Mathf.FloorToInt(point.x / Size), Mathf.FloorToInt(point.y / Size));

        public static RectInt GetArea(Vector2Int cell) => new(cell * Size, Vector2Int.one * Size);

        // Дом, попавший в клетку частично, короче на целые секции. null — в клетке его нет
        public static RectInt? GetApartments(CityBuilding building, Vector2Int cell) {
            RectInt area = GetArea(cell), part = Intersect(building.Area, area);
            int overhang = GetOverhang(building);
            if (IsEndOn(building)) {
                part.yMax = Mathf.Min(part.yMax, area.yMax - overhang);
                return part.width == building.Area.width && part.height * TilesPerMeter >= ApartmentSection.Length ? part : null;
            }

            bool isWhole = part.yMin == building.Area.yMin && part.height == building.Area.height;
            return isWhole && CountSections(building, part) > 0 && part.yMax + overhang < area.yMax ? part : null;
        }

        public static bool IsPublic(CityBuilding building) => building.Kind is BuildingKind.School or BuildingKind.Kindergarten;

        // Двухэтажный универмаг в центре строить ещё не умеем
        public static bool IsSupermarket(CityBuilding building) => building.Kind == BuildingKind.Supermarket && building.Storeys == 1;

        public static bool IsInOneCell(RectInt area) => GetCell(area.min) == GetCell(area.max - Vector2Int.one);

        public static bool IsApartments(CityBuilding building) => building.Kind is BuildingKind.Khrushchevka or BuildingKind.LowRise or BuildingKind.PanelHouse;

        public static bool IsLowRise(CityBuilding building) => building.Kind == BuildingKind.LowRise && building.Storeys <= MaxLowRiseStoreys;

        // Верхние этажи и крыша нарисованы поверх стольких метров за домом
        private static int GetOverhang(CityBuilding building) => GetOverhang(building.Storeys);

        public static int GetOverhang(int storeys) => (PlacedHouse.RoofHeight + (storeys - 1) * Storeys.Height) / TilesPerMeter + OverhangGap;

        // Сколько секций дома длинной стороной к нам помещается в кусок. Целая малоэтажка чуть длиннее или короче, чем на карте
        public static int CountSections(CityBuilding building, RectInt part) {
            int length = part.width * TilesPerMeter;
            if (!IsLowRise(building)) {
                return length / ApartmentSection.Length;
            }

            return part.width == building.Area.width ? Mathf.Max(1, Mathf.RoundToInt(length / (float)LowRiseSection.Length)) : length / LowRiseSection.Length;
        }

        public static int CountSections(CityBuilding building) => CountSections(building, building.Area);

        // Дом стоит к нам торцом, длинной стороной вглубь
        public static bool IsEndOn(CityBuilding building) => building.Area.height > building.Area.width;

        // Клетки, в которые уже можно войти, и сколько в каждой домов
        public static Dictionary<Vector2Int, int> FindOpen(CityPlan city) {
            Dictionary<Vector2Int, int> houses = new();
            Dictionary<Vector2Int, int> apartments = new();
            HashSet<Vector2Int> whole = new();
            HashSet<Vector2Int> closed = city.Utilities.Facilities.SelectMany(f => GetCells(f.Area)).ToHashSet();
            foreach (CityBuilding building in city.Buildings) {
                if (building.Kind == BuildingKind.PrivateHouse) {
                    // Дом на границе клеток может не встать ни в одну, поэтому он не в счёт
                    Vector2Int cell = GetCell(building.Area.center);
                    houses[cell] = houses.GetValueOrDefault(cell) + (Intersect(building.Area, GetArea(cell)).size == building.Area.size ? 1 : 0);
                }

                foreach (Vector2Int cell in GetCells(building.Area)) {
                    bool isApartments = IsApartments(building);
                    if (isApartments && GetApartments(building, cell) is { } part) {
                        apartments[cell] = apartments.GetValueOrDefault(cell) + 1;
                        if (part.size == building.Area.size) {
                            whole.Add(cell);
                        }
                    } else if (isApartments ? !IsSmallCut(building, cell) : !Supported.Contains(building.Kind) || building.Kind == BuildingKind.Supermarket && !IsSupermarket(building)) {
                        closed.Add(cell);
                    }
                }
            }

            foreach ((Vector2Int cell, int count) in apartments) {
                // Одного дома с подъездами хватает на целый двор, если это не обрезок на краю: тот может и не встать
                houses[cell] = houses.GetValueOrDefault(cell) + count + (whole.Contains(cell) || count > 1 ? MinHouses : 0);
            }

            return houses.Where(h => h.Value >= MinHouses && !closed.Contains(h.Key) && city.Ground.IsBuildable(GetArea(h.Key)) && IsSettled(h.Key))
                .ToDictionary(h => h.Key, h => apartments.ContainsKey(h.Key) && h.Value > MinHouses ? h.Value - MinHouses : h.Value);

            // Где домов много, хоть один да встанет, а единственный на всю клетку проверяем
            bool IsSettled(Vector2Int cell) {
                const int surely = 3;
                int withEntrances = apartments.GetValueOrDefault(cell);
                return withEntrances is 0 or >= surely || houses[cell] > withEntrances + MinHouses || DistrictGenerator.HasApartments(city, cell);
            }
        }

        private static bool IsSmallCut(CityBuilding building, Vector2Int cell) {
            RectInt part = Intersect(building.Area, GetArea(cell));
            return Mathf.Max(part.width, part.height) <= MaxCutLength;
        }

        // Если не пересекаются, размер нулевой
        private static RectInt Intersect(RectInt a, RectInt b) {
            Vector2Int min = Vector2Int.Max(a.min, b.min), max = Vector2Int.Min(a.max, b.max);
            return new RectInt(min, Vector2Int.Max(max - min, Vector2Int.zero));
        }

        private static IEnumerable<Vector2Int> GetCells(RectInt area) {
            Vector2Int min = GetCell(area.min), max = GetCell(area.max - Vector2Int.one);
            return new RectInt(min, max - min + Vector2Int.one).GetCells();
        }

        // Улица, у которой в клетке больше всего метров. У проездов имён нет
        public static string GetStreetName(CityPlan city, Vector2Int cell) {
            const int step = 10;
            RectInt area = GetArea(cell);
            return city.Streets.Where(s => s.Name != null)
                .Select(s => (s.Name, Points: Enumerable.Range(0, Mathf.CeilToInt(CityCurve.GetLength(s.Points) / step)).Count(i => area.Contains(Vector2Int.FloorToInt(CityCurve.GetPoint(s.Points, i * step).point)))))
                .Where(s => s.Points > 0).OrderByDescending(s => s.Points).Select(s => s.Name).FirstOrDefault();
        }
    }
}
