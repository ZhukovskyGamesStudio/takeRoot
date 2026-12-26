using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Карта города сверху: по ней выбирают клетку
    public class CityMapPainter {
        private static readonly Color32 Ground = new(118, 134, 82, 255), Forest = new(84, 107, 66, 255), Water = new(88, 122, 142, 255), Rails = new(62, 58, 58, 255);

        private static readonly Dictionary<BlockKind, Color32> Blocks = new() {
            { BlockKind.Private, new Color32(150, 156, 98, 255) }, { BlockKind.Khrushchevka, new Color32(142, 155, 112, 255) }, { BlockKind.Panel, new Color32(146, 156, 124, 255) },
            { BlockKind.OldCenter, new Color32(166, 158, 128, 255) }, { BlockKind.Square, new Color32(188, 178, 160, 255) }, { BlockKind.Park, new Color32(92, 130, 70, 255) },
            { BlockKind.Stadium, new Color32(110, 152, 84, 255) }, { BlockKind.Trade, new Color32(164, 158, 150, 255) }, { BlockKind.Hospital, new Color32(140, 166, 138, 255) },
            { BlockKind.School, new Color32(158, 172, 118, 255) }, { BlockKind.Kindergarten, new Color32(158, 172, 118, 255) }, { BlockKind.Station, new Color32(170, 162, 152, 255) },
            { BlockKind.Garages, new Color32(138, 130, 118, 255) }, { BlockKind.Industry, new Color32(142, 136, 130, 255) }, { BlockKind.Cemetery, new Color32(86, 112, 82, 255) }
        };

        private static readonly Color32 PublicBuilding = new(168, 72, 62, 255), TradeBuilding = new(206, 146, 58, 255), WorkBuilding = new(92, 90, 96, 255), SmallBuilding = new(112, 98, 84, 255);

        private readonly CityPlan _plan;
        private readonly int _metersPerPixel, _width, _height;
        private readonly Color32[] _pixels;

        public CityMapPainter(CityPlan plan, int metersPerPixel) {
            _plan = plan;
            _metersPerPixel = metersPerPixel;
            _width = plan.Area.width / metersPerPixel;
            _height = plan.Area.height / metersPerPixel;
            _pixels = new Color32[_width * _height];
        }

        public Texture2D Paint() {
            for (int y = 0; y < _height; y++) {
                for (int x = 0; x < _width; x++) {
                    bool isForest = Mathf.PerlinNoise(x * _metersPerPixel / 260f + _plan.Center.x, y * _metersPerPixel / 260f + _plan.Center.y * 1.37f) > 0.62f;
                    _pixels[y * _width + x] = _plan.IsRiver(x * _metersPerPixel, y * _metersPerPixel) ? Water : isForest ? Forest : Ground;
                }
            }

            foreach (CityBlock block in _plan.Blocks) {
                Fill(block.Area, Blocks[block.Kind]);
            }

            Fill(_plan.Railway, Rails);
            foreach (CityStreet street in _plan.Streets.OrderByDescending(s => s.Kind)) {
                // Дорога уже улицы: по краям газоны и тротуары
                int margin = street.Kind == StreetKind.Driveway ? 0 : Mathf.Min(street.Area.width, street.Area.height) / 4;
                RectInt road = street.IsHorizontal
                    ? new RectInt(street.Area.xMin, street.Area.yMin + margin, street.Area.width, street.Area.height - 2 * margin)
                    : new RectInt(street.Area.xMin + margin, street.Area.yMin, street.Area.width - 2 * margin, street.Area.height);
                Fill(road, street.Kind == StreetKind.Main ? new Color32(226, 214, 180, 255) : new Color32(206, 202, 192, 255));
            }

            foreach (CityBuilding building in _plan.Buildings) {
                Fill(building.Area, GetColor(building.Kind));
            }

            Texture2D texture = new(_width, _height, TextureFormat.RGB24, false) { filterMode = FilterMode.Point };
            texture.SetPixels32(_pixels);
            texture.Apply();
            return texture;
        }

        private static Color32 GetColor(BuildingKind kind) {
            switch (kind) {
                case BuildingKind.PrivateHouse:
                    return new Color32(122, 82, 62, 255);
                case BuildingKind.Khrushchevka:
                    return new Color32(196, 186, 170, 255);
                case BuildingKind.PanelHouse:
                    return new Color32(222, 222, 224, 255);
                case BuildingKind.OldHouse:
                    return new Color32(202, 162, 112, 255);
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
