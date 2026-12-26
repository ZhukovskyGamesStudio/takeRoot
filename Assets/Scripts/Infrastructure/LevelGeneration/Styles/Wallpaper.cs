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
    }
}
