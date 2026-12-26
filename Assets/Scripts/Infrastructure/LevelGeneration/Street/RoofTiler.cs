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
