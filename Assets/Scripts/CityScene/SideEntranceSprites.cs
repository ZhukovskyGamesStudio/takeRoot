using System;
using UnityEngine;

namespace LevelGeneration {
    // Вход в боковой стене. Опора рисунков — левый нижний угол
    [Serializable]
    public class SideEntranceSprites {
        [field: SerializeField]
        public Sprite Porch { get; private set; }

        [field: SerializeField]
        public Sprite Canopy { get; private set; }

        [field: SerializeField]
        public Sprite Lamp { get; private set; }
    }
}
