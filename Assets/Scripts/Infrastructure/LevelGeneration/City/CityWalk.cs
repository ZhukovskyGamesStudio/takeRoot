using System.Collections.Generic;
using UnityEngine;

namespace LevelGeneration {
    // Те же точки, что даёт CityCurve.GetPoint, но для обхода всей линии мелкими шагами: длины отрезков считаются один раз
    public class CityWalk {
        private readonly Vector2[] _points;
        private readonly float[] _lengths;

        public CityWalk(List<Vector2> points) {
            _points = points.ToArray();
            _lengths = new float[_points.Length];
            Length = CityCurve.GetLength(points);
            for (int i = 1; i < _points.Length; i++) {
                _lengths[i] = Vector2.Distance(_points[i - 1], _points[i]);
            }
        }

        public float Length { get; }

        public (Vector2 point, Vector2 direction) GetPoint(float along) {
            int last = _points.Length - 1, i = 1;
            for (; i < last && along > _lengths[i]; i++) {
                along -= _lengths[i];
            }

            if (last == 0) {
                return (_points[0], Vector2.right);
            }

            Vector2 direction = (_points[i] - _points[i - 1]).normalized;
            return (_points[i - 1] + direction * Mathf.Min(along, _lengths[i]), direction);
        }
    }
}
