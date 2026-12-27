using System;
using System.Collections.Generic;
using UnityEngine;

namespace LevelGeneration {
    // Рисунки одного предмета, отличаются цветом или потёртостями
    [Serializable]
    public class FurnitureViews {
        public List<Sprite> Sprites;
    }
}
