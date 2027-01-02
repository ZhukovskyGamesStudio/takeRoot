using System;
using System.Collections.Generic;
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

        [field: SerializeField]
        [field: Tooltip("Витрина магазина ребром")]
        public Sprite Showcase { get; private set; }

        [field: SerializeField]
        [field: Tooltip("Маркизы и вывески-кронштейны, в том же порядке, что и вывески анфас")]
        public List<Sprite> Awnings { get; private set; }

        [field: SerializeField]
        public List<Sprite> Blades { get; private set; }
    }
}
