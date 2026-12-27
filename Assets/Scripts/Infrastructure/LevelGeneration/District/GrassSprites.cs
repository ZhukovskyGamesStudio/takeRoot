using System;
using System.Collections.Generic;
using UnityEngine;

namespace LevelGeneration {
    // Рисунки одного вида травинок
    [Serializable]
    public class GrassSprites {
        public GrassKind Kind;
        public List<Sprite> Sprites;
    }
}
