using System.Collections.Generic;
using UnityEngine;

namespace LevelGeneration {
    // Город поделён на клетки: в одну из них приходят игроки. Координаты города в метрах, в одном метре две клетки игры
    public static class CityCells {
        public const int Size = 150;
        public const int TilesPerMeter = 2;

        // За дальним краем дома с крышей остаётся ещё столько метров
        private const int OverhangGap = 3;

        // Выше этого дом уже строят как пятиэтажку
        private const int MaxLowRiseStoreys = 3;

        // Что умеем строить. Остановки, гаражи и прочую мелочь пропускаем: без них двор остаётся двором
        private static readonly HashSet<BuildingKind> Supported = new() { BuildingKind.PrivateHouse, BuildingKind.Shed, BuildingKind.Garage, BuildingKind.Transformer, BuildingKind.Shop, BuildingKind.Parking, BuildingKind.BusStop, BuildingKind.Kiosk, BuildingKind.School, BuildingKind.Kindergarten, BuildingKind.Supermarket, BuildingKind.HeatPoint, BuildingKind.TransformerKiosk, BuildingKind.GasCabinet };

        public static Vector2Int GetCell(Vector2 point) => new(Mathf.FloorToInt(point.x / Size), Mathf.FloorToInt(point.y / Size));

        public static RectInt GetArea(Vector2Int cell) => new(cell * Size, Vector2Int.one * Size);

        public static bool IsPublic(CityBuilding building) => building.Kind is BuildingKind.School or BuildingKind.Kindergarten;

        // Двухэтажный универмаг в центре строить ещё не умеем
        public static bool IsSupermarket(CityBuilding building) => building.Kind == BuildingKind.Supermarket && building.Storeys == 1;

        public static bool IsInOneCell(RectInt area) => GetCell(area.min) == GetCell(area.max - Vector2Int.one);

        public static bool IsApartments(CityBuilding building) => building.Kind is BuildingKind.Khrushchevka or BuildingKind.LowRise or BuildingKind.PanelHouse;

        public static bool IsLowRise(CityBuilding building) => building.Kind == BuildingKind.LowRise && building.Storeys <= MaxLowRiseStoreys;

        // Верхние этажи и крыша нарисованы поверх стольких метров за домом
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

        // В квартал уже можно войти: в нём живут, и всё, что на нём стоит, мы умеем строить
        public static bool IsOpen(CityPlan city, CityBlock block) {
            return block.Buildings.Exists(b => IsApartments(b) || b.Kind == BuildingKind.PrivateHouse)
                && block.Buildings.TrueForAll(b => IsApartments(b) || IsSupermarket(b) || b.Kind != BuildingKind.Supermarket && Supported.Contains(b.Kind))
                && !city.Utilities.Facilities.Exists(f => city.GetBlock(f.Area.center) == block);
        }
    }
}
