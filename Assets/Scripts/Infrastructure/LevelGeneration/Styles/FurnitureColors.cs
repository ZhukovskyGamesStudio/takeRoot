using System;
using UnityEngine;

namespace LevelGeneration {
    // Главные цвета мебели по отдельности: крышка, фасад, покрывало. Средний цвет предмета не похож ни на один из них
    [Serializable]
    public class FurnitureColors {
        public Color[] Parts;
    }
}
