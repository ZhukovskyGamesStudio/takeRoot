using UnityEngine;

namespace LevelGeneration {
    // Подвал вдоль и поперёк: x — вдоль магистралей, y — поперёк дома. Так дом фасадом и дом торцом раскладываются одинаково
    public class BasementAxes {
        // Магистрали идут вверх по экрану: стена, у которой они лежат, боковая, и её не видно
        public readonly bool IsUpright;

        // Где поперёк дома лицо стены с трубами и в какую сторону от неё комната
        private readonly float _face;
        private readonly int _inward;

        public BasementAxes(HousePlan house) {
            RectInt mains = house.Basement.Mains;
            IsUpright = mains.height > mains.width;
            bool isAtStart = IsUpright && house.Entrances == Side.East;
            _inward = isAtStart ? 1 : -1;
            _face = isAtStart ? mains.xMin - 0.5f : (IsUpright ? mains.xMax : mains.yMax) - 0.5f;
        }

        // На столько точек от стены с трубами
        public float GetAcross(int pixels) => _face + _inward * pixels / 32f;

        public bool IsInPipeWall(float across) => (across - _face) * _inward < 0f;

        // С какой стороны от across комната, если это стена дома. Стены смотрят на проход
        public int GetInward(float across) => across < _face ? 1 : -1;

        public int GetAlong(Vector2Int cell) => IsUpright ? cell.y : cell.x;

        // Туда и обратно пересчёт один и тот же
        public Vector3 ToAxes(Vector3 point) => IsUpright ? new Vector3(point.y, point.x, point.z) : point;

        public Vector3 ToAxes(Vector2Int cell, float height) => ToAxes(new Vector3(cell.x, cell.y, height));
    }
}
