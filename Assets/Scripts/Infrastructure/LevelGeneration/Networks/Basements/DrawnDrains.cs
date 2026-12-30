using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace LevelGeneration {
    // Стояк стока на рисунке бывает не там, где в данных: PipeTiler отводит его вбок, чтобы он не лёг на свою же трубу.
    // Здесь лежат те же трубы, но с верхом, как он нарисован. По ним рисует линза, а сами данные не меняются
    public static class DrawnDrains {
        private const float Pixel = 1f / 32f;

        // На столько пучок стояков целиком отходит от боковой стены: линии из-за этого не переезжают
        private const float Nudge = 14f * Pixel;

        // Сдвиг вбок короче этого закрыла бы сама стрелка, кусок в перекрытии не нужен
        private const float ShortShift = 0.5f;

        // Раскладка считается один раз, вместе с рисунком
        private static readonly ConditionalWeakTable<HousePlan, List<BasementPipe>> _plans = new();

        // Верх трубы на рисунке: от чашки вниз, в точках
        public readonly struct Top {
            public readonly BasementPipe Pipe;
            public readonly List<Vector3Int> Points;

            public Top(BasementPipe pipe, List<Vector3Int> points) {
                Pipe = pipe;
                Points = points;
            }
        }

        public static IReadOnlyList<BasementPipe> GetPipes(HousePlan basement) {
            if (!_plans.TryGetValue(basement, out List<BasementPipe> pipes)) {
                PipeTiler.Lay(basement, PipeSheet.GetLooks(basement));
                _plans.TryGetValue(basement, out pipes);
            }

            return pipes ?? basement.Pipes;
        }

        public static void Remember(HousePlan basement, IEnumerable<Top> tops) {
            List<BasementPipe> pipes = basement.Pipes.ToList();
            foreach (Top top in tops) {
                Move(pipes, top);
            }

            _plans.Remove(basement);
            _plans.Add(basement, pipes);
        }

        private static void Move(List<BasementPipe> pipes, Top drawn) {
            BasementPipe pipe = drawn.Pipe;
            bool isAtStart = pipe.Start == PipeEnd.Ceiling;
            List<Vector3> way = (isAtStart ? pipe.Way : pipe.Way.Reverse()).ToList(), points = drawn.Points.Select(p => (Vector3)p * Pixel).ToList();
            Vector3 top = way[0];
            List<Vector3> moved = Join(points, way, Pixel) ?? Join(points, way, Nudge);
            if (moved == null || (moved[0] - top).magnitude < Pixel) {
                return;
            }

            Vector3 flange = moved[0];

            if (!isAtStart) {
                moved.Reverse();
            }

            pipes[pipes.IndexOf(pipe)] = new BasementPipe { Kind = pipe.Kind, IsReturn = pipe.IsReturn, Thickness = pipe.Thickness, Way = BasementRouter.Clean(moved), Start = pipe.Start, End = pipe.End };
            Link(pipes, pipe, top, flange);
        }

        // Верх с рисунка, а дальше прежний путь — с первого угла, через который прошла нарисованная труба
        private static List<Vector3> Join(List<Vector3> points, List<Vector3> way, float aside) {
            for (int i = 1; i < way.Count; i++) {
                for (int j = 1; j < points.Count; j++) {
                    if (!IsBetween(way[i], points[j - 1], points[j], aside)) {
                        continue;
                    }

                    // На рисунке всё в целых точках, а куски обязаны идти вдоль осей
                    List<Vector3> joined = points.Take(j).ToList();
                    Vector3 step = points[j] - points[j - 1];
                    for (int axis = 0; axis < 3; axis++) {
                        for (int k = j - 1; k >= 0 && Mathf.Abs(step[axis]) < Pixel / 2f && Mathf.Abs(points[k][axis] - points[j - 1][axis]) < Pixel / 2f; k--) {
                            Vector3 point = joined[k];
                            point[axis] = way[i][axis];
                            joined[k] = point;
                        }
                    }

                    return joined.Concat(way.Skip(i)).ToList();
                }
            }

            return null;
        }

        // Стояк дома остался на месте: от него к чашке труба идёт в перекрытии
        private static void Link(List<BasementPipe> pipes, BasementPipe pipe, Vector3 top, Vector3 flange) {
            const float inSlab = 0.25f;
            int index = pipes.FindIndex(p => p.IsBuried && p.Kind == pipe.Kind && p.Start == PipeEnd.Ceiling && p.End == PipeEnd.Ceiling && (p.Way[^1] - top).magnitude < Pixel);
            // Стояк уже сдвинут при прокладке: вместо того куска один общий
            Vector3 from = index < 0 ? top : pipes[index].Way[0];
            if (index >= 0) {
                pipes.RemoveAt(index);
            }

            if (Mathf.Abs(flange.x - from.x) < ShortShift) {
                return;
            }

            // Вбок у самой чашки: на экране кусок выходит из неё, а не из середины трубы
            float slab = Mathf.Max(from.z, flange.z) + inSlab;
            pipes.Add(new BasementPipe {
                Kind = pipe.Kind, IsReturn = pipe.IsReturn, Thickness = pipe.Thickness, Start = PipeEnd.Ceiling, End = PipeEnd.Ceiling, IsBuried = true,
                Way = BasementRouter.Clean(new[] { from, new Vector3(from.x, from.y, slab), new Vector3(from.x, flange.y, slab), new Vector3(flange.x, flange.y, slab), flange })
            });
        }

        private static bool IsBetween(Vector3 point, Vector3 from, Vector3 to, float aside) {
            Vector3 low = Vector3.Min(from, to) - Vector3.one * Pixel, high = Vector3.Max(from, to) + Vector3.one * Pixel;
            return point.x > low.x + Pixel - aside && point.x < high.x - Pixel + aside && point.y > low.y && point.y < high.y && point.z > low.z && point.z < high.z;
        }
    }
}
