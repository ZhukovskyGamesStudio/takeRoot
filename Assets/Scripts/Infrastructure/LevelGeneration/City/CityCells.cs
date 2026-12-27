using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Город поделён на клетки: в одну из них приходят игроки. Координаты города в метрах, в одном метре две клетки игры
    public static class CityCells {
        public const int Size = 150;
        public const int TilesPerMeter = 2;
        private const int MinHouses = 4;

        // Верхние этажи и крыша нарисованы поверх стольких метров за домом
        private const int ApartmentsOverhang = 19;

        // Что умеем строить. Остановки, гаражи и прочую мелочь пропускаем: без них двор остаётся двором
        private static readonly HashSet<BuildingKind> Supported = new() { BuildingKind.PrivateHouse, BuildingKind.Khrushchevka, BuildingKind.Shed, BuildingKind.Garage, BuildingKind.Transformer, BuildingKind.Shop, BuildingKind.Parking, BuildingKind.BusStop, BuildingKind.Kiosk };

        // Больше такого куска пятиэтажки на краю клетки заметно, что её не хватает
        private const int MaxCutLength = 25;

        public static Vector2Int GetCell(Vector2 point) => new(Mathf.FloorToInt(point.x / Size), Mathf.FloorToInt(point.y / Size));

        public static RectInt GetArea(Vector2Int cell) => new(cell * Size, Vector2Int.one * Size);

        // Дом, попавший в клетку частично, короче на целые секции. null — в клетке его нет
        public static RectInt? GetApartments(CityBuilding building, Vector2Int cell) {
            RectInt area = GetArea(cell), part = Intersect(building.Area, area);
            if (IsEndOn(building)) {
                part.yMax = Mathf.Min(part.yMax, area.yMax - ApartmentsOverhang);
                return part.width == building.Area.width && part.height * TilesPerMeter >= ApartmentSection.Length ? part : null;
            }

            int sections = part.width * TilesPerMeter / ApartmentSection.Length;
            bool isWhole = part.yMin == building.Area.yMin && part.height == building.Area.height;
            return isWhole && sections > 0 && part.yMax + ApartmentsOverhang < area.yMax ? part : null;
        }

        // Дом стоит к нам торцом, длинной стороной вглубь
        public static bool IsEndOn(CityBuilding building) => building.Area.height > building.Area.width;

        // Клетки, в которые уже можно войти, и сколько в каждой домов
        public static Dictionary<Vector2Int, int> FindOpen(CityPlan city) {
            Dictionary<Vector2Int, int> houses = new();
            Dictionary<Vector2Int, int> apartments = new();
            HashSet<Vector2Int> closed = new();
            foreach (CityBuilding building in city.Buildings) {
                if (building.Kind == BuildingKind.PrivateHouse) {
                    Vector2Int cell = GetCell(building.Area.center);
                    houses[cell] = houses.GetValueOrDefault(cell) + 1;
                }

                foreach (Vector2Int cell in GetCells(building.Area)) {
                    if (building.Kind == BuildingKind.Khrushchevka && GetApartments(building, cell).HasValue) {
                        apartments[cell] = apartments.GetValueOrDefault(cell) + 1;
                    } else if (!Supported.Contains(building.Kind) || building.Kind == BuildingKind.Khrushchevka && !IsSmallCut(building, cell)) {
                        closed.Add(cell);
                    }
                }
            }

            foreach ((Vector2Int cell, int count) in apartments) {
                // Одной пятиэтажки хватает на целый двор
                houses[cell] = houses.GetValueOrDefault(cell) + count + MinHouses;
            }

            return houses.Where(h => h.Value >= MinHouses && !closed.Contains(h.Key) && city.Ground.IsFree(GetArea(h.Key), GroundFlags.Water | GroundFlags.Track | GroundFlags.Reserved))
                .ToDictionary(h => h.Key, h => apartments.ContainsKey(h.Key) ? h.Value - MinHouses : h.Value);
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
