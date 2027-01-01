using System;
using System.Collections.Generic;
using UnityEngine;

namespace LevelGeneration {
    // Какие обои, кафель и краска подходят к стилю. Что из этого достанется комнате, решает WallpaperPlanner
    [CreateAssetMenu(fileName = "WallFinishes", menuName = "Scriptable Objects/WallFinishes", order = 0)]
    public class WallFinishes : ScriptableObject {
        [SerializeField]
        private List<RoomFinish> _rooms = new();

        [field: SerializeField]
        [field: Tooltip("Спальня, в которой живут дети")]
        public List<Wallpaper> Kids { get; private set; } = new();

        [field: SerializeField]
        [field: Tooltip("Кухонные фартуки")]
        public List<Apron> Aprons { get; private set; } = new();

        [field: SerializeField]
        [field: Tooltip("Чем оклеена кухня без фартука: то, что можно мыть")]
        public List<Wallpaper> Washable { get; private set; } = new();

        public RoomFinish Get(RoomType room) => _rooms.Find(r => r.Room == room);
    }

    [Serializable]
    public class RoomFinish {
        public RoomType Room;
        public List<Wallpaper> Wallpapers = new();

        [Tooltip("Только в частных домах: вагонка")]
        public List<Wallpaper> InPrivateHouses = new();
    }
}
