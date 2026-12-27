using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace LevelGeneration {
    // Трава и цветы целой клетки города: только тайлы. Объект на каждую клетку травы загружался бы минуту
    public class GroundTiler {
        // Готовая россыпь травы и камней: лужи и валуны на участках лишние, высокой травы посреди газона мало
        private static readonly string[] UnwantedDecor = { "puddle", "stone_big" };
        private const string TallGrass = "grass_big";
        private const float TallGrassChance = 0.35f, PerlinOffset = 100000f;

        // На стриженом газоне цветов и камней почти нет
        private const float MownChance = 0.2f;
        private const int DecorShift = 12, MaxDecorSeed = 1000;

        private readonly System.Random _random;
        private readonly RuleTile _grass;

        public GroundTiler(TileBase grass, int seed) {
            _grass = (RuleTile)grass;
            _random = new System.Random(seed);
        }

        public void DrawGrass(Tilemap tilemap, RectInt area) {
            RuleTile.TilingRule rule = _grass.m_TilingRules[0];
            TileBase[] variants = rule.m_Sprites.Select(CreateTile).ToArray();
            TileBase[] tiles = new TileBase[area.width * area.height];
            for (int i = 0; i < tiles.Length; i++) {
                Vector3Int cell = new(area.x + i % area.width, area.y + i / area.width);
                float value = RuleTile.GetPerlinValue(cell, rule.m_PerlinScale, PerlinOffset);
                tiles[i] = variants[Mathf.Clamp(Mathf.FloorToInt(value * variants.Length), 0, variants.Length - 1)];
            }

            tilemap.SetTilesBlock(new BoundsInt((Vector3Int)area.position, new Vector3Int(area.width, area.height, 1)), tiles);
        }

        // Цветы и камни мимо всего построенного
        public void ScatterDecor(Tilemap tilemap, RectInt area, HashSet<Vector2Int> built, List<RectInt> mown) {
            RandomDecorObject decor = _grass.m_DefaultGameObject.GetComponentInChildren<RandomDecorObject>(true);
            float seed = _random.Next(MaxDecorSeed);
            Dictionary<Sprite, TileBase> tiles = new();
            List<TileChangeData> changes = new();
            foreach (Vector2Int cell in area.GetCells()) {
                Sprite sprite = built.Contains(cell) ? null : decor.PickSprite(cell, seed, _random);
                if (sprite != null && mown.Any(m => m.Contains(cell)) && (sprite.name.StartsWith(TallGrass) || !_random.Chance(MownChance))) {
                    continue;
                }

                if (sprite == null || UnwantedDecor.Any(sprite.name.StartsWith) || sprite.name.StartsWith(TallGrass) && !_random.Chance(TallGrassChance)) {
                    continue;
                }

                if (!tiles.TryGetValue(sprite, out TileBase tile)) {
                    tiles[sprite] = tile = CreateTile(sprite);
                }

                Vector3 shift = new Vector3(_random.Range(-DecorShift, DecorShift), _random.Range(-DecorShift, DecorShift)) / 32f;
                Vector3 scale = new(_random.Chance(0.5f) ? -1f : 1f, 1f, 1f);
                changes.Add(new TileChangeData((Vector3Int)cell, tile, Color.white, Matrix4x4.TRS(shift, Quaternion.identity, scale)));
            }

            tilemap.SetTiles(changes.ToArray(), true);
        }

        private static TileBase CreateTile(Sprite sprite) {
            // Имя Tile занято старым классом
            UnityEngine.Tilemaps.Tile tile = ScriptableObject.CreateInstance<UnityEngine.Tilemaps.Tile>();
            tile.sprite = sprite;
            tile.flags = TileFlags.None;
            tile.colliderType = UnityEngine.Tilemaps.Tile.ColliderType.None;
            return tile;
        }
    }
}
