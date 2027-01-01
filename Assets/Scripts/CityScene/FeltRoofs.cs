using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Tilemaps;
using Random = System.Random;

namespace LevelGeneration {
    // Рубероид на гаражах, сараях, будках и тамбурах. Полотнища нарисованы длинными лентами, каждое кладётся со случайного места,
    // поэтому двух одинаковых крыш нет. Раскладка листа — в felt.py
    public class FeltRoofs {
        private const int Cell = 32, Length = 32, Strips = 6, FrontRow = 2 * Strips + 2, BackRow = 2 * Strips + 3, Bars = Length + 1;
        private const int LeftBar = 0, RightBar = 4, JointBar = 8, EdgeWidth = 3, JointWidth = 16, FrontHeight = 15, BackHeight = 3;

        // Сколько пустого места в крайних клетках: по бокам и у дальнего края, столько же закрывает сверху передний
        private const int Margin = 13;

        // На столько пикселей крыша не доходит до дальнего края своих клеток
        public const int Far = 15;

        // По имени снег узнаёт, как ложиться на кусок: SnowyTops
        public const string EdgeName = "roof_edge";

        // У ряда гаражей крыша общая, но кроет её каждый хозяин сам
        private const float OwnFelt = 0.45f;

        private readonly IReadOnlyList<Texture2D> _sheets;
        private readonly Dictionary<(Texture2D sheet, RectInt piece), TileBase> _tiles = new();
        private readonly Dictionary<(Texture2D sheet, RectInt piece), Sprite> _sprites = new();
        private Roof _roof;
        private Random _random;

        public FeltRoofs(IReadOnlyList<Texture2D> sheets) {
            _sheets = sheets;
        }

        // joined — сторона, которой крыша упирается в стену дома: там у неё нет ни свеса, ни кромки
        public Texture2D Lay(Roof roof, PlacedHouse house, Side joined = Side.None) {
            _roof = roof;
            RectInt cells = roof.Cells;
            _random = new Random(cells.x * 7919 ^ cells.y * 104729);
            bool isLeftOpen = joined != Side.West, isRightOpen = joined != Side.East;
            int first = isLeftOpen ? cells.xMin : cells.xMin + 1, last = isRightOpen ? cells.xMax : cells.xMax - 1;
            List<(int from, Texture2D sheet)> bays = GetBays(house, first);
            for (int i = 0; i < bays.Count; i++) {
                int from = bays[i].from, to = i + 1 < bays.Count ? bays[i + 1].from : last;
                LayBay(bays[i].sheet, from, to, cells, i % 2, isLeftOpen && i == 0, isRightOpen && i == bays.Count - 1);
                if (i > 0) {
                    AddBar(bays[i].sheet, JointBar, JointWidth, from - 0.5f - JointWidth / 2f / Cell, cells, 2, Far);
                }
            }

            if (isLeftOpen) {
                AddBar(bays[0].sheet, LeftBar, EdgeWidth, first - 0.5f + (float)Margin / Cell, cells, 2, Far);
            }

            if (isRightOpen) {
                AddBar(bays[^1].sheet, RightBar, EdgeWidth, last - 0.5f - (float)(Margin + EdgeWidth) / Cell, cells, 2, Far);
            }

            return bays[0].sheet;
        }

        private List<(int from, Texture2D sheet)> GetBays(PlacedHouse house, int first) {
            Texture2D usual = _random.Pick(_sheets);
            List<(int from, Texture2D sheet)> bays = new() { (first, usual) };
            foreach (RoomPlan room in house.Plan.Rooms.Where(r => r.Type is RoomType.Garage or RoomType.Shed).OrderBy(r => r.Bounds.xMin).Skip(1)) {
                Texture2D sheet = _random.Chance(OwnFelt) ? _random.Pick(_sheets) : usual;
                if (sheet != bays[^1].sheet) {
                    bays.Add((house.Position.x + room.Bounds.xMin, sheet));
                }
            }

            return bays;
        }

        private void LayBay(Texture2D sheet, int from, int to, RectInt cells, int lift, bool isLeftOpen, bool isRightOpen) {
            // Сверху не остаётся обрезка полотна со швом у самой кромки. lift поднимает швы на полполотна: у соседей по ряду они не сходятся в одну линию
            int shift = cells.height % 2 + lift, strip = 0, start = 0, next = 0;
            List<int> order = Enumerable.Range(0, Strips).OrderBy(_ => _random.Next()).ToList();
            for (int y = cells.yMin; y < cells.yMax; y++) {
                bool isSeam = (y - cells.yMin + shift) % 2 == 0;
                if (isSeam || y == cells.yMin) {
                    // Все шесть полотнищ по кругу: то же самое ложится снова только через шесть метров
                    strip = order[next++ % Strips];
                    start = _random.Next(Length);
                }

                int row = strip * 2 + (isSeam ? 1 : 0);
                int top = y == cells.yMax - 1 ? Far : 0, bottom = y == cells.yMin ? Cell - Far : Cell;
                for (int x = from; x < to; x++) {
                    int left = isLeftOpen && x == from ? Margin : 0, right = isRightOpen && x == to - 1 ? Cell - Margin : Cell;
                    _roof.Tilemap.SetTile(new Vector3Int(x, y), GetTile(sheet, (x - from + start) % Length, row, new RectInt(left, top, right - left, bottom - top)));
                }
            }

            float begin = from - 0.5f + (isLeftOpen ? (float)Margin / Cell : 0f), end = to - 0.5f - (isRightOpen ? (float)Margin / Cell : 0f);
            AddBand(sheet, FrontRow, FrontHeight, begin, end, cells.yMin - 0.5f + (float)(Cell - Far - FrontHeight) / Cell);
            AddBand(sheet, BackRow, BackHeight, begin, end, cells.yMax - 1.5f + (float)(Cell - Far - BackHeight) / Cell);
        }

        private void AddBand(Texture2D sheet, int row, int height, float from, float to, float y) {
            for (float x = from; x < to; x += Length) {
                int width = Mathf.RoundToInt(Mathf.Min(Length, to - x) * Cell);
                _roof.AddShadow(GetSprite(sheet, new RectInt(0, row * Cell, width, height), row == FrontRow ? sheet.name : EdgeName), new Vector2(x, y));
            }
        }

        // Стоячая полоска от переднего края до дальнего
        private void AddBar(Texture2D sheet, int bar, int width, float x, RectInt cells, int bottom, int top) {
            const int longest = 2 * Strips * Cell;
            int height = cells.height * Cell - bottom - top;
            for (int y = 0; y < height; y += longest) {
                int part = Mathf.Min(longest, height - y);
                _roof.AddShadow(GetSprite(sheet, new RectInt(Bars * Cell + bar, 0, width, part), EdgeName), new Vector2(x, cells.yMin - 0.5f + (float)(bottom + y) / Cell));
            }
        }

        // Место на листе считается от левого верхнего угла, как в скрипте рисования
        private static Rect GetRect(Texture2D sheet, RectInt piece) => new(piece.x, sheet.height - piece.yMax, piece.width, piece.height);

        private Sprite GetSprite(Texture2D sheet, RectInt piece, string name) {
            if (!_sprites.TryGetValue((sheet, piece), out Sprite sprite)) {
                _sprites[(sheet, piece)] = sprite = Sprite.Create(sheet, GetRect(sheet, piece), Vector2.zero, Cell, 0, SpriteMeshType.FullRect);
                sprite.name = name;
            }

            return sprite;
        }

        // У крайних клеток видна только часть рисунка, но стоит она там же, где стояла бы у целой
        private TileBase GetTile(Texture2D sheet, int column, int row, RectInt seen) {
            RectInt piece = new(column * Cell + seen.x, row * Cell + seen.y, seen.width, seen.height);
            if (!_tiles.TryGetValue((sheet, piece), out TileBase tile)) {
                Vector2 pivot = new((Cell / 2f - seen.x) / seen.width, (seen.yMax - Cell / 2f) / seen.height);
                _tiles[(sheet, piece)] = tile = RoofTiler.CreateTile(Sprite.Create(sheet, GetRect(sheet, piece), pivot, Cell, 0, SpriteMeshType.FullRect));
            }

            return tile;
        }
    }
}
