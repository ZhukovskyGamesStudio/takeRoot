using UnityEngine;

namespace LevelGeneration {
    // Дом вдоль и поперёк: Along — вдоль магистралей. Так они одинаково считаются для домов в обе стороны
    public readonly struct HouseAxes {
        private readonly bool _isUpright;

        // Клетки крайних стен
        public readonly int AlongMin, AlongMax, AcrossMin, AcrossMax;

        public HouseAxes(RectInt bounds, bool isUpright) {
            _isUpright = isUpright;
            Vector2Int min = bounds.min, max = bounds.max - Vector2Int.one;
            (AlongMin, AcrossMin) = _isUpright ? (min.y, min.x) : (min.x, min.y);
            (AlongMax, AcrossMax) = _isUpright ? (max.y, max.x) : (max.x, max.y);
        }

        public Vector2Int At(int along, int across) => _isUpright ? new Vector2Int(across, along) : new Vector2Int(along, across);

        public int GetAlong(Vector2Int cell) => _isUpright ? cell.y : cell.x;

        public int GetAcross(Vector2Int cell) => _isUpright ? cell.x : cell.y;
    }
}
