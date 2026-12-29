using UnityEngine;

namespace LevelGeneration {
    // Половина секции или вся секция: x считается от её края внутрь, у отражённой — справа налево
    public readonly struct BasementFrame {
        private readonly Vector2Int _origin;
        private readonly int _width;
        private readonly bool _isMirrored;

        public BasementFrame(Vector2Int origin, int width, bool isMirrored) {
            _origin = origin;
            _width = width;
            _isMirrored = isMirrored;
        }

        public RectInt At(int x, int y, int width, int height) => new(_origin.x + (_isMirrored ? _width - x - width : x), _origin.y + y, width, height);
    }
}