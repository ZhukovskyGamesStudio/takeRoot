using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Две лежачие трубы одной сети, которые не соединены, на экране не ложатся вплотную друг под другом: иначе читаются одной.
    // Та, что тоньше, меняет высоту вместе с куском, который на ней идёт вглубь. А сток на лице стены выходит из-за трубы, которая его закрыла
    public class BasementRows {
        // Просвет между краями и общий кусок, который ещё не считается
        private const float Gap = 4f / 32f, Short = 6f / 32f, Near = 0.02f;

        // Просвет до труб других сетей
        private const float ForeignGap = 3f / 32f;

        private const float Step = 1f / 16f, Farthest = 1.25f, Highest = 5.6875f;

        // Отвесный кусок короче рисуется узлом из обрубков
        private const float Shortest = 12f / 32f;

        private readonly HousePlan _basement;

        // Вместе с проёмами: над ними стена продолжается
        private readonly HashSet<Vector2Int> _walls;
        private readonly List<BasementPipe> _pipes;
        private readonly HashSet<BasementPipe> _moved = new();

        public static BasementRows Spread(HousePlan basement, IEnumerable<BasementPipe> moved) {
            BasementRows rows = new(basement);
            rows._moved.UnionWith(moved);
            rows._pipes.ForEach(rows.ShowDrain);
            for (int i = 0; i < rows._pipes.Count; i++) {
                for (int j = i + 1; j < rows._pipes.Count; j++) {
                    rows.Part(rows._pipes[i], rows._pipes[j]);
                }
            }

            return rows;
        }

        private BasementRows(HousePlan basement) {
            _basement = basement;
            _walls = basement.Walls.Concat(basement.Passages.Where(p => p.IsInHorizontalWall).SelectMany(p => p.Area.GetCells())).ToHashSet();
            _pipes = basement.Pipes.Where(p => !p.IsBuried && p.Kind is not (NetworkKind.LowVoltage or NetworkKind.Telecom)).ToList();
        }

        // Лежит ли сдвинутая труба на экране поверх предмета на стене
        public bool IsBehindMoved(Rect area, float depth) => _moved.Any(p => GetDrawn(p, p.Way) is var way && Enumerable.Range(1, way.Length - 1).Any(i => Mathf.Min(way[i - 1].y, way[i].y) < depth && BasementRisers.GetScreen(way[i - 1], way[i], GetRadius(p)).Overlaps(area)));

        // Отвод стока, который весь в поперечной стене, нарисован на её лице. Если чужая лежачая труба закрывает его почти целиком,
        // он ложится выше и спускается к своему стояку уже у самого тройника
        private void ShowDrain(BasementPipe drain) {
            // Тройник шире самой трубы
            const float shortest = 0.5f, gap = 6f / 32f;
            if (GetFace(drain) == null || drain.Way.Length != 3 || !IsLying(drain.Way[1], drain.Way[2]) || !IsCovered(drain)) {
                return;
            }

            Vector3 top = drain.Way[0], turn = drain.Way[1], end = drain.Way[2];
            HashSet<Rect> covered = BasementColumns.GetCovered(_basement, GetDrawn(drain, drain.Way), GetRadius(drain), false);
            for (float height = turn.z + shortest; height <= top.z - shortest; height += Step) {
                Vector3[] way = { top, new(turn.x, turn.y, height), new(end.x, end.y, height), end }, drawn = GetDrawn(drain, way);
                bool isFree = _basement.Pipes.Where(p => p != drain && !p.IsBuried).All(p => !IsClose(drain, drawn, p, GetDrawn(p, p.Way), gap) && (IsSame(p, drain) || !Hits(drain, drawn, p) || Hits(drain, GetDrawn(drain, drain.Way), p)));
                if (isFree && BasementColumns.GetCovered(_basement, drawn, GetRadius(drain), false).All(covered.Contains)) {
                    drain.Way = way;
                    _moved.Add(drain);
                    return;
                }
            }
        }

        // Закрыта ли чужими лежачими трубами ближе к нам на большей части длины
        private bool IsCovered(BasementPipe drain) {
            Vector3[] way = GetDrawn(drain, drain.Way);
            float low = Mathf.Min(way[1].x, way[2].x), high = Mathf.Max(way[1].x, way[2].x), row = way[1].y + way[1].z, hidden = 0f;
            foreach (BasementPipe pipe in _pipes.Where(p => p.Kind != drain.Kind)) {
                for (int i = 1; i < pipe.Way.Length; i++) {
                    Vector3 from = pipe.Way[i - 1], to = pipe.Way[i];
                    if (IsLying(from, to) && from.y < way[1].y && Mathf.Abs(from.y + from.z - row) < GetRadius(pipe)) {
                        hidden = Mathf.Max(hidden, Mathf.Min(high, Mathf.Max(from.x, to.x)) - Mathf.Max(low, Mathf.Min(from.x, to.x)));
                    }
                }
            }

            return hidden > (high - low) / 2f;
        }

        // Где труба нарисована: сток из стены выносят на её лицо
        private Vector3[] GetDrawn(BasementPipe pipe, Vector3[] way) => GetFace(pipe) is { } face ? way.Select(p => new Vector3(p.x, face, p.z)).ToArray() : way;

        private float? GetFace(BasementPipe pipe) => pipe.Way.All(p => _walls.Contains(Vector2Int.RoundToInt(p))) ? PipeTiler.GetDrainFace(_basement, pipe) : null;

        private void Part(BasementPipe a, BasementPipe b) {
            if (!IsSame(a, b) || !IsClose(a, a.Way, b, b.Way, Gap) || IsLinked(a, b)) {
                return;
            }

            (BasementPipe thin, BasementPipe thick) = GetRadius(a) <= GetRadius(b) ? (a, b) : (b, a);
            if (!Lift(thin)) {
                Lift(thick);
            }
        }

        private bool Lift(BasementPipe pipe) {
            for (float step = Step; step <= Farthest; step += Step) {
                foreach (float lift in new[] { -step, step }) {
                    foreach ((int first, int last) in GetRuns(pipe)) {
                        if (TryLift(pipe, first, last, lift)) {
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        // Врезанные в этот кусок ветки едут вместе с ним до своего отвесного куска
        private bool TryLift(BasementPipe pipe, int first, int last, float lift) {
            Dictionary<BasementPipe, (int First, int Last)> runs = new() { [pipe] = (first, last) };
            foreach (BasementPipe branch in GetBranches(pipe, first, last)) {
                bool isStart = branch.Start == PipeEnd.Joint && IsOn(branch.Way[0], pipe.Way, first, last);
                float height = branch.Way[isStart ? 0 : ^1].z;
                int length = (isStart ? branch.Way : branch.Way.Reverse()).TakeWhile(p => p.z == height).Count();
                int from = isStart ? 0 : branch.Way.Length - length, to = from + length - 1;
                if (length == branch.Way.Length || GetBranches(branch, from, to).Any(p => p != pipe)) {
                    return false;
                }

                runs[branch] = (from, to);
            }

            Dictionary<BasementPipe, Vector3[]> ways = runs.ToDictionary(r => r.Key, r => r.Key.Way.Select((p, i) => i >= r.Value.First && i <= r.Value.Last ? p + Vector3.forward * lift : p).ToArray());
            if (runs.Any(r => !IsFree(r.Key, ways, r.Value.First, r.Value.Last))) {
                return false;
            }

            foreach ((BasementPipe moved, Vector3[] way) in ways) {
                moved.Way = BasementRouter.Clean(way);
                _moved.Add(moved);
            }

            return true;
        }

        private IEnumerable<BasementPipe> GetBranches(BasementPipe pipe, int first, int last) => first == last ? Enumerable.Empty<BasementPipe>() : _pipes.Where(p => p != pipe && IsSame(p, pipe) && (IsOn(p.Way[0], pipe.Way, first, last) || IsOn(p.Way[^1], pipe.Way, first, last)));

        // Куски на одной высоте между двумя отвесными
        private IEnumerable<(int, int)> GetRuns(BasementPipe pipe) {
            for (int first = 1; first < pipe.Way.Length - 1; first++) {
                int last = first;
                while (last + 1 < pipe.Way.Length && pipe.Way[last + 1].z == pipe.Way[first].z) {
                    last++;
                }

                if (last > first && last < pipe.Way.Length - 1 && pipe.Way[first - 1].z != pipe.Way[first].z) {
                    yield return (first, last);
                }

                first = last;
            }
        }

        private bool IsFree(BasementPipe pipe, Dictionary<BasementPipe, Vector3[]> ways, int first, int last) {
            Vector3[] way = ways[pipe];
            if (way[first].z < BasementRouter.LowestAbove || way[first].z > Highest || first > 0 && IsStub(first, first - 1) || last < way.Length - 1 && IsStub(last, last + 1)) {
                return false;
            }

            float radius = GetRadius(pipe);
            foreach (BasementPipe other in _basement.Pipes.Where(p => p != pipe && !p.IsBuried)) {
                bool isSame = IsSame(pipe, other);
                Vector3[] place = ways.TryGetValue(other, out Vector3[] moved) ? moved : other.Way;
                bool isBad = IsClose(pipe, way, other, place, isSame ? Gap : ForeignGap) && (isSame ? !IsLinked(pipe, other) && !WasClose(other, Gap) : !WasClose(other, ForeignGap));
                if (isBad || !ways.ContainsKey(other) && Hits(pipe, way, other) && !Hits(pipe, pipe.Way, other)) {
                    return false;
                }
            }

            HashSet<Rect> covered = BasementColumns.GetCovered(_basement, pipe.Way, radius, false);
            return BasementColumns.GetCovered(_basement, way, radius, false).All(covered.Contains);

            // Кого раздвигаем, те и сейчас рядом, но на новом месте им нельзя; у врезанных веток терпимо то, что было
            bool WasClose(BasementPipe other, float gap) => (first == 0 || last == way.Length - 1 || !IsSame(pipe, other)) && IsClose(pipe, pipe.Way, other, other.Way, gap);

            bool IsStub(int turn, int next) => Mathf.Abs(way[turn].z - way[next].z) is var length && length > Near && length < Shortest && length < Mathf.Abs(pipe.Way[turn].z - pipe.Way[next].z);
        }

        private static bool Hits(BasementPipe pipe, Vector3[] way, BasementPipe other) => Enumerable.Range(1, way.Length - 1).Any(i => Enumerable.Range(1, other.Way.Length - 1).Any(j => BasementRisers.IsNear(way[i - 1], way[i], other.Way[j - 1], other.Way[j], GetRadius(pipe) + GetRadius(other))));

        // Лежат ли где-нибудь на экране друг под другом ближе gap
        private static bool IsClose(BasementPipe pipe, Vector3[] way, BasementPipe other, Vector3[] place, float gap) {
            float apart = GetRadius(pipe) + GetRadius(other) + gap;
            for (int i = 1; i < way.Length; i++) {
                if (!IsLying(way[i - 1], way[i])) {
                    continue;
                }

                for (int j = 1; j < place.Length; j++) {
                    Vector3 from = place[j - 1], to = place[j];
                    if (IsLying(from, to) && Mathf.Abs(way[i].y + way[i].z - to.y - to.z) < apart && Mathf.Min(Mathf.Max(way[i - 1].x, way[i].x), Mathf.Max(from.x, to.x)) - Mathf.Max(Mathf.Min(way[i - 1].x, way[i].x), Mathf.Min(from.x, to.x)) > Short) {
                        return true;
                    }
                }
            }

            return false;
        }

        private static bool IsLying(Vector3 from, Vector3 to) => from.x != to.x && from.y == to.y && from.z == to.z;

        private static bool IsSame(BasementPipe a, BasementPipe b) => a.Kind == b.Kind && a.IsReturn == b.IsReturn;

        private static bool IsLinked(BasementPipe a, BasementPipe b) => IsJoined(a, b) || IsJoined(b, a);

        private static bool IsJoined(BasementPipe pipe, BasementPipe host) => pipe.Start == PipeEnd.Joint && IsOn(pipe.Way[0], host.Way, 0, host.Way.Length - 1) || pipe.End == PipeEnd.Joint && IsOn(pipe.Way[^1], host.Way, 0, host.Way.Length - 1);

        private static bool IsOn(Vector3 point, Vector3[] way, int first, int last) => Enumerable.Range(first, last - first).Any(i => BasementRisers.IsNear(point, point, way[i], way[i + 1], Near));

        private static float GetRadius(BasementPipe pipe) => BasementSpace.GetRadius(pipe.Kind, pipe.Thickness);
    }
}
