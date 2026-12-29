using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Подвал бывает не под всем домом. Труба к стояку за его стеной идёт в земле: такой кусок отделяется и виден только в линзе
    public class BasementEarth {
        private const float Step = 0.5f;

        private readonly HousePlan _basement;
        private readonly BasementAxes _axes;

        public BasementEarth(HousePlan basement, BasementAxes axes) {
            _basement = basement;
            _axes = axes;
        }

        // Отдаёт трубы плану, уже в клетках дома
        public void AddAll(IEnumerable<BasementPipe> pipes) {
            foreach (BasementPipe pipe in pipes) {
                Vector3[] way = pipe.Way.Select(_axes.ToAxes).ToArray();
                if (pipe.IsBuried) {
                    pipe.Way = way;
                    _basement.Pipes.Add(pipe);
                } else {
                    Cut(pipe, way);
                }
            }
        }

        private void Cut(BasementPipe pipe, Vector3[] way) {
            List<Vector3> part = new() { way[0] };
            bool isBuried = !IsInside(way[0]);
            PipeEnd start = pipe.Start;
            for (int i = 1; i < way.Length; i++) {
                Vector3 from = way[i - 1], along = (way[i] - from).normalized;
                float length = (way[i] - from).magnitude;
                for (float passed = 0f; passed < length; passed += Step) {
                    Vector3 point = from + along * Mathf.Min(length, passed + Step);
                    if (IsInside(point) == isBuried) {
                        Vector3 border = from + along * passed;
                        part.Add(border);
                        Add(PipeEnd.Wall);
                        (part, isBuried, start) = (new List<Vector3> { border }, !isBuried, PipeEnd.Wall);
                    }
                }

                part.Add(way[i]);
            }

            Add(pipe.End);

            void Add(PipeEnd end) {
                Vector3[] cut = BasementRouter.Clean(part);
                if (cut.Length > 1) {
                    _basement.Pipes.Add(new BasementPipe { Kind = pipe.Kind, IsReturn = pipe.IsReturn, Thickness = pipe.Thickness, Way = cut, Start = start, End = end, IsBuried = isBuried });
                }
            }
        }

        private bool IsInside(Vector3 point) => _basement.IsInside(new Vector2Int(Mathf.RoundToInt(point.x), Mathf.RoundToInt(point.y)));
    }
}
