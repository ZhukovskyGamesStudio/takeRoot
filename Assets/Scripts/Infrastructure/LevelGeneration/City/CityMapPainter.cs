using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Карта города сверху: по ней выбирают клетку
    public class CityMapPainter {
        private static readonly Color32 Ground = new(118, 134, 82, 255), Forest = new(84, 107, 66, 255), Water = new(88, 122, 142, 255), Rails = new(52, 48, 48, 255), Road = new(206, 202, 192, 255), MainRoad = new(226, 214, 180, 255), Asphalt = new(128, 126, 124, 255);

        private static readonly Dictionary<BlockKind, Color32> Blocks = new() {
            { BlockKind.Private, new Color32(150, 156, 98, 255) }, { BlockKind.LowRise, new Color32(160, 156, 122, 255) }, { BlockKind.Khrushchevka, new Color32(142, 155, 112, 255) }, { BlockKind.Panel, new Color32(146, 156, 124, 255) },
            { BlockKind.OldCenter, new Color32(166, 158, 128, 255) }, { BlockKind.Square, new Color32(188, 178, 160, 255) }, { BlockKind.Park, new Color32(92, 130, 70, 255) },
            { BlockKind.Stadium, new Color32(110, 152, 84, 255) }, { BlockKind.Trade, new Color32(164, 158, 150, 255) }, { BlockKind.Hospital, new Color32(140, 166, 138, 255) },
            { BlockKind.Supermarket, new Color32(164, 158, 150, 255) }, { BlockKind.School, new Color32(158, 172, 118, 255) }, { BlockKind.Kindergarten, new Color32(158, 172, 118, 255) }, { BlockKind.Station, new Color32(170, 162, 152, 255) },
            { BlockKind.Garages, new Color32(138, 130, 118, 255) }, { BlockKind.Industry, new Color32(142, 136, 130, 255) }, { BlockKind.Cemetery, new Color32(86, 112, 82, 255) }
        };

        private static readonly Color32 PublicBuilding = new(168, 72, 62, 255), TradeBuilding = new(206, 146, 58, 255), WorkBuilding = new(92, 90, 96, 255), SmallBuilding = new(112, 98, 84, 255);

        // Порядок — слева направо, если на карте под одной улицей лежит несколько сетей
        public static readonly IReadOnlyList<(NetworkKind kind, Color32 color)> Networks = new (NetworkKind, Color32)[] {
            (NetworkKind.Storm, new Color32(96, 214, 196, 255)), (NetworkKind.Sewer, new Color32(190, 122, 72, 255)), (NetworkKind.ColdWater, new Color32(72, 150, 255, 255)), (NetworkKind.Heat, new Color32(238, 66, 56, 255)),
            (NetworkKind.MidVoltage, new Color32(255, 158, 40, 255)), (NetworkKind.Telecom, new Color32(222, 116, 236, 255)), (NetworkKind.Gas, new Color32(252, 236, 72, 255))
        };

        public static readonly Color32 PowerLine = new(244, 240, 255, 255);
        private static readonly Color32 FaintPowerLine = new(146, 148, 138, 255);
        private static readonly Color32 Facility = new(196, 104, 84, 255), Fence = new(58, 44, 44, 255), Pylon = new(40, 36, 52, 255);

        // Мачты 110 кВ стоят примерно через столько метров
        private const float PylonStep = 200f;

        // Толщина выбранной сети в пикселях карты
        private const float SelectedTrunk = 4f, SelectedBranch = 2.5f;

        private readonly CityPlan _plan;
        private readonly int _metersPerPixel, _width, _height;
        public Vector2Int Size => new(_width, _height);
        private Color32[] _pixels;

        public CityMapPainter(CityPlan plan, int metersPerPixel) {
            _plan = plan;
            _metersPerPixel = metersPerPixel;
            _width = plan.Area.width / metersPerPixel;
            _height = plan.Area.height / metersPerPixel;
            _pixels = new Color32[_width * _height];
        }

        // Без объектов Unity, поэтому можно и в фоновом потоке
        public Color32[] Paint() {
            for (int y = 0; y < _height; y++) {
                for (int x = 0; x < _width; x++) {
                    _pixels[y * _width + x] = GetGround(new Vector2(x + 0.5f, y + 0.5f) * _metersPerPixel);
                }
            }

            // Дорога уже улицы: по краям газоны и тротуары
            foreach (CityStreet street in _plan.Streets.OrderByDescending(s => s.Kind)) {
                DrawLine(street.Points, street.Kind == StreetKind.Driveway ? street.Width * 0.75f : street.Width * 0.5f, street.Kind == StreetKind.Main ? MainRoad : Road);
            }

            foreach (CityDrive drive in _plan.Drives) {
                DrawLine(drive.Points, 3f, Road);
            }

            foreach (CityTrack track in _plan.Tracks) {
                DrawLine(track.Points, 3f, Rails);
            }

            foreach (CityBuilding building in _plan.Buildings) {
                Fill(building.Area, GetColor(building.Kind));
            }

            return _pixels;
        }

        // Станции и ЛЭП поверх готовой карты, а если выбрана сеть, то и всё, что лежит под улицами. Сама карта остаётся прежней
        public Color32[] PaintUtilities(Color32[] map, NetworkKind? selected) {
            _pixels = (Color32[])map.Clone();
            for (int i = 0; selected != null && i < Networks.Count; i++) {
                if (Networks[i].kind != selected) {
                    PaintFaint(Networks[i].kind, Networks[i].color, (i - (Networks.Count - 1) / 2f) * _metersPerPixel);
                }
            }

            foreach ((NetworkKind kind, Color32 color) in Networks.Where(n => n.kind == selected)) {
                // Ствол поверх веток и толще их
                foreach (CityMain main in GetMains(kind)) {
                    DrawLine(main.Points, (main.IsTrunk ? SelectedTrunk : SelectedBranch) * _metersPerPixel, color);
                }
            }

            // ЛЭП видно всегда, но рядом с выбранной сетью она не должна быть ярче неё
            Color32 power = selected is null or NetworkKind.HighVoltage ? PowerLine : FaintPowerLine;
            foreach (CityMain line in GetMains(NetworkKind.HighVoltage)) {
                DrawLine(line.Points, (selected == NetworkKind.HighVoltage ? SelectedTrunk : SelectedBranch) * _metersPerPixel, power);
                float length = CityCurve.GetLength(line.Points);
                for (float along = PylonStep / 2f; along < length; along += PylonStep) {
                    Vector2Int foot = Vector2Int.RoundToInt(CityCurve.GetPoint(line.Points, along).point);
                    Fill(new RectInt(foot - Vector2Int.one * _metersPerPixel, 3 * _metersPerPixel * Vector2Int.one), Pylon);
                }
            }

            foreach (CityFacility facility in _plan.Utilities.Facilities) {
                Fill(facility.Area, Fence);
                Fill(new RectInt(facility.Area.position + _metersPerPixel * Vector2Int.one, facility.Area.size - 2 * _metersPerPixel * Vector2Int.one), Facility);
            }

            return _pixels;
        }

        private IEnumerable<CityMain> GetMains(NetworkKind kind) => _plan.Utilities.Mains.Where(m => m.Kind == kind).OrderBy(m => m.IsTrunk);

        // Остальные сети едва видны и лежат рядом, каждая на своём месте. Там, где куски одной сети сошлись, она не гуще
        private void PaintFaint(NetworkKind kind, Color32 color, float shift) {
            const float alpha = 0.25f;
            Color32[] below = _pixels;
            _pixels = (Color32[])below.Clone();
            Color32 mark = new(color.r, color.g, color.b, 0);
            foreach (CityMain main in GetMains(kind)) {
                DrawLine(CityCurve.Shift(main.Points, IsForward(main.Points) ? shift : -shift), _metersPerPixel, mark);
            }

            for (int i = 0; i < _pixels.Length; i++) {
                if (_pixels[i].a == 0) {
                    _pixels[i] = Color32.Lerp(below[i], color, alpha);
                }
            }
        }

        // Соседние куски одной трубы сдвигаются в одну сторону, куда бы по ним ни текло
        private static bool IsForward(List<Vector2> points) {
            Vector2 along = points[^1] - points[0];
            return Mathf.Abs(along.x) > Mathf.Abs(along.y) ? along.x > 0f : along.y < 0f;
        }

        private Color32 GetGround(Vector2 point) {
            if (_plan.Ground.Has(point, GroundFlags.Water)) {
                return Water;
            }

            BlockKind block = _plan.Ground.GetBlock(point);
            if (block != BlockKind.Field) {
                return Blocks[block];
            }

            return Mathf.PerlinNoise(point.x / 260f + _plan.Center.x, point.y / 260f + _plan.Center.y) > 0.62f ? Forest : Ground;
        }

        private void DrawLine(IReadOnlyList<Vector2> points, float width, Color32 color) {
            // Чуть больше половины: линия точно между двумя рядами пикселей иначе пропадает
            float radius = Mathf.Max(0.52f, width / 2f / _metersPerPixel);
            for (int i = 1; i < points.Count; i++) {
                Vector2 from = points[i - 1] / _metersPerPixel, along = points[i] / _metersPerPixel - from;
                Vector2 min = Vector2.Min(from, from + along), max = Vector2.Max(from, from + along);
                for (int y = Mathf.Max(0, (int)(min.y - radius)); y <= Mathf.Min(_height - 1, (int)(max.y + radius)); y++) {
                    for (int x = Mathf.Max(0, (int)(min.x - radius)); x <= Mathf.Min(_width - 1, (int)(max.x + radius)); x++) {
                        Vector2 offset = new Vector2(x + 0.5f, y + 0.5f) - from;
                        float part = Mathf.Clamp01(Vector2.Dot(offset, along) / Mathf.Max(along.sqrMagnitude, 0.01f));
                        if ((offset - along * part).sqrMagnitude <= radius * radius) {
                            _pixels[y * _width + x] = color;
                        }
                    }
                }
            }
        }

        private static Color32 GetColor(BuildingKind kind) {
            switch (kind) {
                case BuildingKind.PrivateHouse:
                    return new Color32(122, 82, 62, 255);
                case BuildingKind.Khrushchevka:
                    return new Color32(196, 186, 170, 255);
                case BuildingKind.PanelHouse:
                    return new Color32(222, 222, 224, 255);
                case BuildingKind.LowRise:
                    return new Color32(202, 162, 112, 255);
                case BuildingKind.Parking:
                case BuildingKind.Platform:
                    return Asphalt;
                case BuildingKind.Shop:
                case BuildingKind.Supermarket:
                case BuildingKind.Mall:
                case BuildingKind.Market:
                case BuildingKind.Kiosk:
                case BuildingKind.BusStop:
                case BuildingKind.GasStation:
                    return TradeBuilding;
                case BuildingKind.Workshop:
                case BuildingKind.Warehouse:
                case BuildingKind.BoilerHouse:
                    return WorkBuilding;
                case BuildingKind.Shed:
                case BuildingKind.Garage:
                case BuildingKind.Transformer:
                    return SmallBuilding;
                default:
                    return PublicBuilding;
            }
        }

        private void Fill(RectInt area, Color32 color) {
            int xMin = Mathf.Max(0, Mathf.RoundToInt(area.xMin / (float)_metersPerPixel)), xMax = Mathf.Min(_width, Mathf.Max(xMin + 1, Mathf.RoundToInt(area.xMax / (float)_metersPerPixel)));
            int yMin = Mathf.Max(0, Mathf.RoundToInt(area.yMin / (float)_metersPerPixel)), yMax = Mathf.Min(_height, Mathf.Max(yMin + 1, Mathf.RoundToInt(area.yMax / (float)_metersPerPixel)));
            for (int y = yMin; y < yMax; y++) {
                for (int x = xMin; x < xMax; x++) {
                    _pixels[y * _width + x] = color;
                }
            }
        }
    }
}
