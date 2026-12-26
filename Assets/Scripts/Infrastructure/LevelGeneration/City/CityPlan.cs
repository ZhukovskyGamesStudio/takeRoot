using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // План всего города. Размеры в метрах, в одном метре две клетки игры
    public class CityPlan {
        public RectInt Area;
        public Vector2Int Center;

        // Середина русла по высоте карты: x для каждого метра y
        public int[] RiverCenters;
        public const int RiverWidth = 44;

        public RectInt Railway;
        public readonly List<CityStreet> Streets = new();
        public readonly List<CityBlock> Blocks = new();
        public readonly List<CityBuilding> Buildings = new();

        public int Population => Buildings.Sum(b => b.Residents);

        // Ближайшее место в эту сторону, где нет ни улиц, ни кварталов. У края карты остаётся там, где стояло
        public RectInt FindFree(RectInt area, Vector2Int direction) {
            const int step = 10;
            RectInt place = area;
            while (Streets.Any(s => s.Area.Overlaps(place)) || Blocks.Any(b => b.Area.Overlaps(place))) {
                place.position += direction * step;
                if (place.xMin < Area.xMin || place.yMin < Area.yMin || place.xMax > Area.xMax || place.yMax > Area.yMax) {
                    return area;
                }
            }

            return place;
        }

        public bool IsRiver(int x, int y) => y >= 0 && y < RiverCenters.Length && Mathf.Abs(x - RiverCenters[y]) * 2 <= RiverWidth;
    }

    public class CityStreet {
        public RectInt Area;
        public StreetKind Kind;
        public string Name;

        public bool IsHorizontal => Area.width >= Area.height;
    }

    public class CityBlock {
        public RectInt Area;
        public BlockKind Kind;
        public string Name;
    }

    public class CityBuilding {
        public RectInt Area;
        public BuildingKind Kind;
        public int Storeys = 1;
        public int Residents;
        public string Name;

        // Магазин, аптека или парикмахерская на первом этаже жилого дома
        public bool HasShop;
    }

    // По убыванию ширины
    public enum StreetKind {
        Main,
        District,
        Local,
        Driveway
    }

    public enum BlockKind {
        Field,
        Private,
        Khrushchevka,
        Panel,
        OldCenter,
        Square,
        Park,
        Stadium,
        Trade,
        Hospital,
        School,
        Kindergarten,
        Station,
        Garages,
        Industry,
        Cemetery
    }

    public enum BuildingKind {
        PrivateHouse,
        Shed,
        Khrushchevka,
        PanelHouse,
        OldHouse,
        Administration,
        CultureHouse,
        Monument,
        Shop,
        Supermarket,
        Mall,
        Market,
        Kiosk,
        BusStop,
        School,
        Kindergarten,
        Hospital,
        Clinic,
        Office,
        Police,
        FireStation,
        Church,
        RailwayStation,
        BusStation,
        GasStation,
        Workshop,
        Warehouse,
        BoilerHouse,
        Transformer,
        Garage,
        Grandstand
    }
}
