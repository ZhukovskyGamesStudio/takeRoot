using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // План всего города. Размеры в метрах, в одном метре две клетки игры
    public class CityPlan {
        public RectInt Area;
        public Vector2 Center;

        public readonly List<CityWater> Water = new();
        public readonly List<CityTrack> Tracks = new();
        public readonly List<CityStreet> Streets = new();
        public readonly List<CityDrive> Drives = new();
        public readonly List<CityBuilding> Buildings = new();
        public readonly List<CityPlace> Places = new();

        // Пустые места внутри кварталов
        public readonly List<CityGreen> Greens = new();

        // Отведённые участки: парк, больница, школа. Улицы их обходят
        public readonly List<RectInt> Plots = new();
        public CityGround Ground;
        public CityUtilities Utilities = new();

        public int Population => Buildings.Sum(b => b.Residents);

        // Выезды почти вплотную друг к другу и выезд у самого перекрёстка. Ровно напротив другой дороги можно
        public bool IsNearJunction(Vector2 exit) {
            const float distance = 20f, joint = 2f;
            List<List<Vector2>> near = Streets.Select(s => s.Points).Concat(Drives.Select(d => d.Points)).Where(l => CityCurve.IsNear(l, exit, distance)).ToList();
            if (near.Any(l => new[] { l[0], l[^1] }.Any(e => Vector2.Distance(e, exit) is > joint and < distance))) {
                return true;
            }

            // Сквозной перекрёсток: у улиц там нет концов
            foreach (List<Vector2> road in near.Where(l => CityCurve.IsNear(l, exit, joint))) {
                float along = CityCurve.GetNearest(road, exit).along;
                for (float step = joint; step < distance; step++) {
                    foreach (Vector2 point in new[] { CityCurve.GetPoint(road, along - step).point, CityCurve.GetPoint(road, along + step).point }) {
                        if (Vector2.Distance(point, exit) > joint && near.Any(l => l != road && CityCurve.IsNear(l, point, 1f) && !CityCurve.IsNear(l, exit, joint))) {
                            return true;
                        }
                    }
                }
            }

            return false;
        }
    }

    // Русло — ломаная с шириной, пруд — контур
    public class CityWater {
        public List<Vector2> Points;
        public float Width;
        public bool IsPond;
    }

    public class CityTrack {
        public List<Vector2> Points;

        // Станционный путь или подъездной к заводу. По остальным ходят поезда и электрички
        public bool IsSiding;
    }

    public class CityStreet {
        public List<Vector2> Points;
        public StreetKind Kind;
        public string Name;

        // В частном секторе и у заводов бордюров и тротуаров нет, а кое-где нет и асфальта
        public bool IsRural, IsDirt;

        public float Width => Widths[(int)Kind];

        // От забора до забора: проезжая часть, обочины и тротуары
        private static readonly float[] Widths = { 28f, 20f, 14f, 8f };
    }

    // Проезд внутри двора мимо подъездов
    public class CityDrive {
        public List<Vector2> Points;
    }

    // Гуща деревьев или сквер с дорожками и лавками
    public class CityGreen {
        public RectInt Area;
        public bool IsGarden;
    }

    public class CityPlace {
        public Vector2 Position;
        public BlockKind Kind;
        public string Name;
    }

    // Здания стоят ровно по сторонам карты даже на косой улице: в игре они видны только спереди
    public class CityBuilding {
        public RectInt Area;
        public BuildingKind Kind;
        public int Storeys = 1;
        public int Residents;
        public string Name;

        // Магазин, аптека или парикмахерская на первом этаже жилого дома
        public bool HasShop;

        // С какой стороны двор у дома, стоящего торцом к нам
        public Side? Yard;

        // Дома одного двора отделаны одинаково. Какой это стиль из конфига, по кругу
        public int Style;

        // Огороженный участок школы или детского сада вместе со зданием
        public RectInt Plot;
    }

    // По убыванию ширины
    public enum StreetKind {
        Main,
        District,
        Local,
        Driveway
    }

    public enum BlockKind : byte {
        Field,
        Private,
        LowRise,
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
        Cemetery,
        Supermarket
    }

    public enum BuildingKind {
        PrivateHouse,
        Shed,
        LowRise,
        Khrushchevka,
        PanelHouse,
        Administration,
        CultureHouse,
        Monument,
        Shop,
        Supermarket,
        Mall,
        Market,
        Kiosk,
        BusStop,
        Parking,
        School,
        Kindergarten,
        Hospital,
        Clinic,
        Office,
        Police,
        FireStation,
        Church,
        RailwayStation,
        Platform,
        BusStation,
        GasStation,
        Workshop,
        Warehouse,
        BoilerHouse,
        Transformer,
        Garage,
        Grandstand,

        // Центральный тепловой пункт квартала
        HeatPoint,

        // Железный киоск с трансформатором в частном секторе
        TransformerKiosk,

        // Жёлтый шкаф: понижает давление газа для квартала
        GasCabinet
    }
}
