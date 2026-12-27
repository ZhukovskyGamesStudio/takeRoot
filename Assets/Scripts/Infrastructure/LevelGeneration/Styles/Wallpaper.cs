using UnityEngine;
using UnityEngine.Tilemaps;

namespace LevelGeneration {
    // Обои клеятся поверх готовой стены, между карнизом и плинтусом
    [CreateAssetMenu(fileName = "Wallpaper", menuName = "Scriptable Objects/Wallpaper", order = 0)]
    public class Wallpaper : ScriptableObject {
        [field: SerializeField]
        public TileBase Wall { get; private set; }

        [field: SerializeField]
        [field: Tooltip("Короткий кусок над дверью или аркой")]
        public TileBase Lintel { get; private set; }

        [field: SerializeField]
        [field: Tooltip("Наружная стена второго этажа, без цоколя. Только у фасадов")]
        public TileBase UpperWall { get; private set; }

        [field: SerializeField]
        [field: Tooltip("Над балконной дверью. Только у пятиэтажки")]
        public TileBase UpperLintel { get; private set; }

        [field: SerializeField]
        [field: Tooltip("Стык плит против поперечной стены дома. Только у панельных фасадов")]
        public Wallpaper Seam { get; private set; }

        [field: SerializeField]
        [field: Tooltip("Тот же стык, но плита слева, справа или с обеих сторон другого цвета")]
        public Wallpaper SeamAccentLeft { get; private set; }

        [field: SerializeField]
        public Wallpaper SeamAccentRight { get; private set; }

        [field: SerializeField]
        public Wallpaper SeamAccentBoth { get; private set; }

        [field: SerializeField]
        [field: Tooltip("Другой цвет у комнат с балконом")]
        public Wallpaper Accent { get; private set; }
    }
}
