using System;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace LevelGeneration {
    // Порожек на стыке двух полов
    [Serializable]
    public class ThresholdTiles {
        [Tooltip("В поперечной стене планка у ближнего края клетки, в боковой — у правого")]
        public TileBase Across, Along;
    }
}
