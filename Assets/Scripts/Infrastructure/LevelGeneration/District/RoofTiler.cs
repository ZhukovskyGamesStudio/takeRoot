using System.Collections.Generic;
using System.Linq;
using Random = System.Random;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace LevelGeneration {
    // Двускатная крыша: дальний скат, конёк, ближний скат. Конёк выше стен, поэтому ближнего ската видно больше
    public static class RoofTiler {
        private const float NearSlopeShare = 0.7f;
        // Скат темнеет от конька к свесу ступенями
        private const float EavesShade = 0.84f;
        private const int ShadeSteps = 5;

        // После двадцати основных кусков идут поношенные: сначала ближний скат, потом дальний
        private const int FirstWorn = 20, WornLevels = 6;
        private const float WearScale = 0.13f;
        private const int PixelsPerCell = 32;

        // Номера кусков: левый край, середина, правый край и середина со мхом
        private static readonly int[] Top = { 1, 2, 4, 3 }, Far = { 5, 6, 8, 7 }, Ridge = { 9, 10, 12, 11 }, Near = { 13, 14, 16, 15 }, Eaves = { 17, 18, 20, 19 };

        public static int GetRidgeY(RectInt cells) => cells.yMin + Mathf.RoundToInt((cells.height - 1) * NearSlopeShare);

        public static void Lay(Tilemap tilemap, RectInt cells, IReadOnlyList<Sprite> sprites) {
            Random random = new(cells.x * 7919 + cells.y);
            TileBase[] tiles = sprites.Select(CreateTile).ToArray();
            int ridge = GetRidgeY(cells);
            HashSet<Vector2Int> moss = GrowMoss(cells, ridge, random);
            float seed = random.Range(0, 1000) + 0.5f;
            foreach (Vector2Int cell in cells.allPositionsWithin) {
                int[] row = cell.y == cells.yMin ? Eaves : cell.y == cells.yMax - 1 ? Top : cell.y == ridge ? Ridge : cell.y < ridge ? Near : Far;
                int column = cell.x == cells.xMin ? 0 : cell.x == cells.xMax - 1 ? 2 : moss.Contains(cell) ? 3 : 1;
                int worn = column == 1 && (row == Near || row == Far) ? GetWorn(cell, row == Near, seed, random) : -1;
                tilemap.SetTile((Vector3Int)cell, tiles[worn < 0 ? row[column] - 1 : worn]);
                float shade = GetShade(cell, cells, ridge);
                tilemap.SetColor((Vector3Int)cell, new Color(shade, shade, shade));
            }
        }

        // Рубероид полосами в две клетки, внизу полосы шов. Куски: девять с краями (снизу вверх, слева направо), левый и правый край со швом,
        // серединки без шва и со швом. Последняя серединка — поперечный стык рулонов
        public static void LayFlat(Tilemap tilemap, RectInt cells, IReadOnlyList<Sprite> sprites) {
            const int edges = 9, sides = 2, rollLength = 20, minJointShift = 4;
            Random random = new(cells.x * 7919 + cells.y);
            TileBase[] tiles = sprites.Select(CreateTile).ToArray();
            int middles = (tiles.Length - edges - sides) / 2, joint = 0;
            for (int y = 0; y < cells.height; y++) {
                bool isSeam = y % 2 == 1;
                if (isSeam) {
                    joint = (joint + random.Range(minJointShift, rollLength - minJointShift)) % rollLength;
                }

                // Верхняя полоса уходит под край, на нём стыка нет
                bool hasJoints = y > 0 && (isSeam ? y + 1 : y) < cells.height - 1;
                int row = y == 0 ? 0 : y == cells.height - 1 ? 2 : 1;
                for (int x = 0; x < cells.width; x++) {
                    int column = x == 0 ? 0 : x == cells.width - 1 ? 2 : 1;
                    int piece = row * 3 + column;
                    if (row == 1 && column == 1) {
                        bool isJoint = hasJoints && x % rollLength == joint;
                        piece = edges + sides + (isSeam ? middles : 0) + (isJoint ? middles - 1 : random.Range(0, middles - 2));
                    } else if (row == 1 && isSeam) {
                        piece = edges + column / 2;
                    }

                    tilemap.SetTile(new Vector3Int(cells.xMin + x, cells.yMin + y), tiles[piece]);
                }
            }
        }

        // То же, но с парапетом и тремя тонами рубероида: соседние рулоны легли в разные годы. Лист и порядок кусков — в flatroofs.py
        public static void LaySheet(Tilemap tilemap, RectInt cells, Texture2D sheet) {
            const int grits = 4, tones = 3, rollLength = 20, minShift = 5;
            const float baseTone = 0.55f;
            Random random = new(cells.x * 7919 + cells.y);
            int columns = sheet.width / PixelsPerCell, rows = sheet.height / PixelsPerCell;
            TileBase[,] tiles = new TileBase[columns, rows];
            for (int column = 0; column < columns; column++) {
                for (int row = 0; row < rows; row++) {
                    Rect piece = new(column * PixelsPerCell, (rows - 1 - row) * PixelsPerCell, PixelsPerCell, PixelsPerCell);
                    tiles[column, row] = CreateTile(Sprite.Create(sheet, piece, Vector2.one / 2f, PixelsPerCell, 0, SpriteMeshType.FullRect));
                }
            }

            int joint = random.Next(rollLength);
            for (int y = 0; y < cells.height; y++) {
                bool isEdge = y == 0 || y == cells.height - 1, isSeam = y % 2 == 1;
                if (isSeam) {
                    joint = (joint + random.Range(minShift, rollLength - minShift)) % rollLength;
                }

                // Две клетки одной полосы одного тона, поэтому тон зависит только от полосы и номера рулона
                int strip = (y + 1) / 2, stripTone = cells.x * 31 + cells.y + strip * 7;
                for (int x = 0; x < cells.width; x++) {
                    int column = x == 0 ? 0 : x == cells.width - 1 ? columns - 1 : 1 + random.Next(grits), row = y == 0 ? rows - 1 : 0;
                    if (!isEdge) {
                        int roll = (x + rollLength - joint) / rollLength;
                        Random look = new(stripTone * 131 + roll);
                        // Больше половины рулонов одного тона, иначе крыша похожа на паркет
                        int tone = look.Chance(baseTone) ? tones / 2 : look.Next(tones);
                        row = 1 + tone * 2 + (isSeam ? 1 : 0);
                        column = x > 1 && x < cells.width - 1 && x % rollLength == joint ? columns - 2 : column;
                    }

                    tilemap.SetTile(new Vector3Int(cells.xMin + x, cells.yMin + y), tiles[column, row]);
                }
            }
        }

        // Шатровая крыша нарисована одним листом на каждую ориентацию дома: углы и повторяемая середина. Размеры те же, что в lowrise.py
        public static void LayHip(Tilemap tilemap, RectInt cells, HipRoof roof, bool isEndOn) {
            const int left = 16, middleColumns = 16, right = 15, near = 24, middleRows = 10, far = 9;
            Texture2D sheet = isEndOn ? roof.EndOn : roof.Front;
            Dictionary<Vector2Int, TileBase> tiles = new();
            foreach (Vector2Int cell in cells.allPositionsWithin) {
                Vector2Int place = cell - cells.min;
                Vector2Int piece = isEndOn ? new Vector2Int(place.x, GetPiece(place.y, cells.height, near, middleRows, far)) : new Vector2Int(GetPiece(place.x, cells.width, left, middleColumns, right), place.y);
                if (!tiles.TryGetValue(piece, out TileBase tile)) {
                    tiles[piece] = tile = CreateTile(Sprite.Create(sheet, new Rect(piece * PixelsPerCell, Vector2.one * PixelsPerCell), Vector2.one / 2f, PixelsPerCell, 0, SpriteMeshType.FullRect));
                }

                tilemap.SetTile((Vector3Int)cell, tile);
            }
        }

        private static int GetPiece(int place, int length, int start, int middle, int end) {
            return place < start ? place : place >= length - end ? start + middle + end - (length - place) : start + (place - start) % middle;
        }

        private static float GetShade(Vector2Int cell, RectInt cells, int ridge) {
            if (cell.y > ridge) {
                return 1f;
            }

            float slope = (ridge - cell.y) / (float)Mathf.Max(1, ridge - cells.yMin);
            return Mathf.Lerp(1f, EavesShade, Mathf.Round(slope * ShadeSteps) / ShadeSteps);
        }

        // Мох растёт кучками там, где сыро: у конька и у свеса
        private static HashSet<Vector2Int> GrowMoss(RectInt cells, int ridge, Random random) {
            HashSet<Vector2Int> moss = new();
            int groups = random.Range(1, 2);
            for (int i = 0; i < groups; i++) {
                int y = i % 2 == 0 ? cells.yMin : ridge;
                int start = random.Range(cells.xMin + 1, cells.xMax - 5), width = random.Range(2, 4);
                for (int x = start; x < start + width; x++) {
                    // Кусок со мхом один, подряд он узнаётся
                    if (moss.Contains(new Vector2Int(x - 1, y)) || !random.Chance(0.7f)) {
                        continue;
                    }

                    moss.Add(new Vector2Int(x, y));
                    if (random.Chance(0.3f)) {
                        moss.Add(new Vector2Int(x, y + 1));
                    }
                }
            }

            return moss;
        }

        // Поношенная черепица — пятнами: где-то почти новая, где-то старая. Возвращает номер куска или -1
        private static int GetWorn(Vector2Int cell, bool isNear, float seed, Random random) {
            float noise = Mathf.PerlinNoise(seed + cell.x * WearScale, seed + cell.y * WearScale);
            int level = Mathf.RoundToInt(noise * (WornLevels + 2)) - 2 + random.Range(0, 1);
            return level < 0 ? -1 : FirstWorn + (isNear ? 0 : WornLevels) + Mathf.Min(level, WornLevels - 1);
        }

        private static TileBase CreateTile(Sprite sprite) {
            UnityEngine.Tilemaps.Tile tile = ScriptableObject.CreateInstance<UnityEngine.Tilemaps.Tile>();
            tile.sprite = sprite;
            // Иначе у тайла нельзя менять оттенок
            tile.flags = TileFlags.None;
            tile.colliderType = UnityEngine.Tilemaps.Tile.ColliderType.None;
            return tile;
        }
    }
}
