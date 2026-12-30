using UnityEngine;

namespace LevelGeneration {
    // Откуда начинается труба подвала. У ввода с улицы сначала короткий кусок от наружной стены, потом подъём под потолок
    public readonly struct PipeStart {
        public readonly Vector3 Point;
        public readonly PipeEnd End;

        // Точка в стене, откуда труба выходит
        public readonly Vector3? Wall;

        public PipeStart(Vector3 point, PipeEnd end, Vector3? wall = null) {
            Point = point;
            End = end;
            Wall = wall;
        }
    }
}
