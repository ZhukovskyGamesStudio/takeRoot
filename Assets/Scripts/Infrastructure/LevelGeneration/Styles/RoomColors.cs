using UnityEngine;

namespace LevelGeneration {
    // Цвета отделки и мебели: по ним FloorPlanner не кладёт пол в цвет стен и шкафов. Считает Tools/ArtGeneration/room_colors.py
    [CreateAssetMenu(fileName = "RoomColors", menuName = "Scriptable Objects/RoomColors", order = 0)]
    public class RoomColors : ScriptableObject {
        [field: SerializeField]
        public AYellowpaper.SerializedCollections.SerializedDictionary<FloorType, Color> Floors { get; private set; } = new();

        [field: SerializeField]
        public AYellowpaper.SerializedCollections.SerializedDictionary<Wallpaper, Color> Wallpapers { get; private set; } = new();

        [field: SerializeField]
        [field: Tooltip("Мебель в цветах стиля")]
        public AYellowpaper.SerializedCollections.SerializedDictionary<Sprite, FurnitureColors> Furniture { get; private set; } = new();

        [field: SerializeField]
        [field: Tooltip("Мебель, которую стиль не перекрашивает")]
        public AYellowpaper.SerializedCollections.SerializedDictionary<FurnitureType, FurnitureColors> PlainFurniture { get; private set; } = new();
    }
}
