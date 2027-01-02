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

        // Земля города, поделённая улицами. У города из старой раскладки их нет
        public readonly List<CityBlock> Blocks = new();
        public CityBlockMap BlockMap;

        // null — здесь улица или поле
        public CityBlock GetBlock(UnityEngine.Vector2 point) => BlockMap.Get(point) is var id and > 0 ? Blocks[id - 1] : null;

        // Пустые места внутри кварталов
        public readonly List<CityGreen> Greens = new();

        // Отведённые участки: парк, больница, школа. Улицы их обходят
        public readonly List<RectInt> Plots = new();
        public CityGround Ground;
        public CityUtilities Utilities = new();

        public int Population => Buildings.Sum(b => b.Residents);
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

        // Идёт по старому центру: газона у дороги нет, тротуары широкие
        public bool IsCentral;

        // Граница квартала: улица остаётся целой, даже если кончается у леса
        public bool IsFixed;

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

        // Постоянный номер в городе: по нему вещь узнают из любого окна
        public int Id;

        public int EntranceCount;

        // Что внутри торгового центра
        public List<string> Tenants;

        // С какой стороны подъезды: запад или восток у дома торцом к нам, юг или север у дома длинной стороной до пяти этажей.
        // Не задано — как сложится: у длинной стороны с нашей, у торца со стороны двора
        public Side? Entrances;

        // Куда смотрит магазин первого этажа. Не задано — напротив подъездов, если их сторона задана, иначе к нам
        public Side? Shops;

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
