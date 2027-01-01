using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace LevelGeneration {
    // Кухонный фартук: полоса плитки или панелей над столешницей и плитой. Клеится поверх обоев
    [CreateAssetMenu(fileName = "Apron", menuName = "Scriptable Objects/Apron", order = 0)]
    public class Apron : ScriptableObject {
        private const int PixelsPerCell = 32, Height = 56;

        // На сколько пикселей низ рисунка выше точки опоры: у пола и за столешницей фартука нет. Доли пикселя такие же, как у обоев
        private const float Bottom = 35.16f;

        // Полосы на листе снизу вверх: плита со столом, один стол, одна плита. У каждой свои края
        private static readonly int[] Widths = { 8, 6, 2 };

        [SerializeField]
        private Texture2D _sheet;

        [field: SerializeField]
        [field: Tooltip("Обои, с которыми не сочетается")]
        public List<Wallpaper> ClashingWallpapers { get; private set; } = new();

        [field: SerializeField]
        public List<FloorType> ClashingFloors { get; private set; } = new();

        private readonly Dictionary<(int width, int cell), Tile> _tiles = new();

        public static bool IsFit(int width) => System.Array.IndexOf(Widths, width) >= 0;

        // Кусок полосы шириной width клеток, cell — какой по счёту слева
        public TileBase GetTile(int width, int cell) {
            if (!_tiles.TryGetValue((width, cell), out Tile tile) || tile == null) {
                Rect area = new(cell * PixelsPerCell, System.Array.IndexOf(Widths, width) * Height, PixelsPerCell, Height);
                tile = CreateInstance<Tile>();
                tile.colliderType = Tile.ColliderType.None;
                tile.sprite = Sprite.Create(_sheet, area, new Vector2(0.5f, -Bottom / Height), PixelsPerCell, 0, SpriteMeshType.FullRect);
                _tiles[(width, cell)] = tile;
            }

            return tile;
        }
    }
}
