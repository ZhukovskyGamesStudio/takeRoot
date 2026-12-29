using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Откуда начинается труба подвала. У ввода с улицы сначала короткий кусок от наружной стены, потом подъём под потолок
    public readonly struct PipeStart {
        public readonly Vector3 Point;
        public readonly PipeEnd End;
        private readonly Vector3? _wall;

        public PipeStart(Vector3 point, PipeEnd end, Vector3? wall = null) {
            Point = point;
            End = end;
            _wall = wall;
        }

        public Vector3[] Lead(Vector3[] way) => _wall is { } wall ? BasementRouter.Clean(way.Prepend(wall)) : way;
    }
}
