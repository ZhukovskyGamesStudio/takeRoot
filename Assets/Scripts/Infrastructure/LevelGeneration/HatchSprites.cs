using System;
using UnityEngine;

namespace LevelGeneration {
    // Люк колодца на асфальте и на газоне
    [Serializable]
    public class HatchSprites {
        [field: SerializeField]
        public Sprite OnRoad { get; private set; }

        [field: SerializeField]
        [field: Tooltip("С бетонным кольцом. Пусто, если такой люк везде одинаковый")]
        public Sprite OnLawn { get; private set; }
    }
}
