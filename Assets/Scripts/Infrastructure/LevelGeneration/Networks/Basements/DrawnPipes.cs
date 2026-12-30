using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace LevelGeneration {
    // Трубы подвала бывают нарисованы не там, где проложены: PipeTiler разводит стояки, выпрямляет шаги и прячет куски в стенах.
    // Здесь лежат пути с рисунка: линза ведёт по ним яркую линию, а чего на рисунке нет, отмечено как IsBuried. Сами данные не меняются
    public class DrawnPipes {
        private const float Pixel = 1f / 32f;

        // Сдвиг вбок короче этого закрыла бы сама стрелка, кусок в перекрытии не нужен
        private const float ShortShift = 0.5f;

        // Раскладка считается один раз, вместе с рисунком
        private static readonly ConditionalWeakTable<HousePlan, List<BasementPipe>> _plans = new();

        // Труба на рисунке, в точках
        public class Line {
            public List<Vector3Int> Points;
            public PipeEnd Start, End;

            // Чей это конец в данных. Пусто, если труба ушла в стену и выходит из неё в другом месте
            public BasementPipe StartPipe, EndPipe, Pipe;

            // Труба, в которую врезан конец
            public List<Vector3Int> StartHost, EndHost;
        }

        private readonly List<BasementPipe> _data, _pipes = new();

        // Продолжения в земле и перекрытии, которые уже присоединены к рисунку
        private readonly HashSet<BasementPipe> _joined = new();

        // Точки экрана, где труба каждого вида видна: оси прямых кусков и целиком колена с тройниками
        private readonly Dictionary<PipeLook, HashSet<Vector2Int>> _seen = new();
        private readonly bool _isOld;

        private DrawnPipes(HousePlan basement, IEnumerable<PipePiece> pieces) {
            _data = basement.Pipes.ToList();
            _isOld = basement.IsApartments && !basement.IsTall;
            foreach (PipePiece piece in pieces) {
                if (!PipeSheet.TryGetLook(piece.Source, out PipeLook look, out PipeAxis? axis)) {
                    continue;
                }

                if (!_seen.TryGetValue(look, out HashSet<Vector2Int> seen)) {
                    _seen[look] = seen = new HashSet<Vector2Int>();
                }

                const int middle = PipeSheet.Cell / 2;
                RectInt area = new(piece.Target, piece.Source.size);
                area = axis == null ? area : axis == PipeAxis.Across ? new RectInt(area.x, area.y + middle, area.width, 1) : new RectInt(area.x + middle, area.y, 1, area.height);
                for (int x = area.xMin; x < area.xMax; x++) {
                    for (int y = area.yMin; y < area.yMax; y++) {
                        seen.Add(new Vector2Int(x, y));
                    }
                }
            }
        }

        public static IReadOnlyList<BasementPipe> GetPipes(HousePlan basement) {
            if (!_plans.TryGetValue(basement, out List<BasementPipe> pipes)) {
                PipeTiler.Lay(basement, PipeSheet.GetLooks(basement));
                _plans.TryGetValue(basement, out pipes);
            }

            return pipes ?? basement.Pipes;
        }

        // links — где трубы соединены, а на рисунке этого не видно, hidden — трубы, которых на рисунке нет
        public static void Remember(HousePlan basement, IEnumerable<PipePiece> pieces, IEnumerable<Line> lines, IEnumerable<(BasementPipe Pipe, Vector3Int From, Vector3Int To)> links, IEnumerable<BasementPipe> hidden) {
            DrawnPipes drawn = new(basement, pieces);
            foreach (Line line in lines.Where(l => l.Points.Count > 1)) {
                drawn.Add(line);
            }

            foreach ((BasementPipe pipe, Vector3Int from, Vector3Int to) in links) {
                drawn.AddHidden(pipe, GetSteps((Vector3)from * Pixel, (Vector3)to * Pixel), PipeEnd.Joint, PipeEnd.Joint);
            }

            foreach (BasementPipe pipe in hidden) {
                drawn.AddUnseen(pipe);
            }

            drawn._pipes.AddRange(drawn._data.Where(p => p.IsBuried && !drawn._joined.Contains(p)));
            _plans.Remove(basement);
            _plans.Add(basement, drawn._pipes);
        }

        private void Add(Line line) {
            List<Vector3> way = line.Points.Select(p => (Vector3)p * Pixel).ToList();
            PipeEnd start = AddEnd(line.StartPipe, line.Start, way, line.StartHost);
            way.Reverse();
            PipeEnd end = AddEnd(line.EndPipe, line.End, way, line.EndHost);
            way.Reverse();
            Split(line.Pipe, way, start, end);
        }

        // Часть пути бывает внутри стены или за ней: там труба не нарисована, и линия бледная
        private void Split(BasementPipe pipe, List<Vector3> way, PipeEnd start, PipeEnd end) {
            // Короче этого разрыв закрывает сама линия
            const int shortest = 4;
            HashSet<Vector2Int> seen = _seen.GetValueOrDefault(PipeSheet.GetLook(pipe, _isOld)) ?? new HashSet<Vector2Int>();
            List<(Vector3 Point, bool IsSeen, bool IsCorner)> places = new();
            for (int i = 1; i < way.Count; i++) {
                int length = Mathf.Max(Mathf.RoundToInt(Mathf.Max(Mathf.Abs(way[i].x - way[i - 1].x), Mathf.Abs(way[i].y + way[i].z - way[i - 1].y - way[i - 1].z)) / Pixel), 1);
                bool isUpright = Mathf.Abs(way[i].x - way[i - 1].x) < Pixel / 2f;
                for (int step = i == 1 ? 0 : 1; step <= length; step++) {
                    Vector3 point = step == length ? way[i] : Vector3.Lerp(way[i - 1], way[i], (float)step / length);
                    places.Add((point, IsSeen(point, isUpright), step == 0 || step == length));
                }
            }

            List<int> cuts = new() { 0 };
            for (int from = 0, to; from < places.Count; from = to) {
                to = from;
                while (to < places.Count && places[to].IsSeen == places[from].IsSeen) {
                    to++;
                }

                if (!places[from].IsSeen && to - from >= shortest) {
                    cuts.Add(Mathf.Max(from - 1, 0));
                    cuts.Add(Mathf.Min(to, places.Count - 1));
                }
            }

            cuts.Add(places.Count - 1);
            bool isHidden = false;
            for (int i = 1; i < cuts.Count; i++, isHidden = !isHidden) {
                (int from, int to) = (cuts[i - 1], cuts[i]);
                if (from == to) {
                    continue;
                }

                List<Vector3> part = Enumerable.Range(from, to - from + 1).Where(j => j == from || j == to || places[j].IsCorner).Select(j => places[j].Point).ToList();
                _pipes.Add(Create(pipe, part, from == 0 ? start : PipeEnd.Joint, to == places.Count - 1 ? end : PipeEnd.Joint, isHidden));
            }

            bool IsSeen(Vector3 point, bool isUpright) {
                const int near = 2;
                Vector2Int place = Vector2Int.RoundToInt(new Vector2(point.x, point.y + point.z) / Pixel), across = isUpright ? Vector2Int.right : Vector2Int.up;
                return Enumerable.Range(-near, near * 2 + 1).Any(i => seen.Contains(place + across * i));
            }
        }

        // Возвращает, чем этот конец кончается на схеме. way начинается с него
        private PipeEnd AddEnd(BasementPipe pipe, PipeEnd end, List<Vector3> way, List<Vector3Int> host) {
            Vector3 drawn = way[0];
            if (host != null) {
                way.InsertRange(0, GetSteps(GetNearest(host, drawn), drawn).SkipLast(1));
                return PipeEnd.Joint;
            }

            if (pipe == null || end == PipeEnd.Joint) {
                // Дальше она идёт в стене, а если и там её нет, просто кончилась: линия доходит до самого среза
                return pipe == null ? PipeEnd.Joint : PipeEnd.Device;
            }

            bool isStart = IsStart(pipe, end, drawn);
            Vector3 place = isStart ? pipe.Way[0] : pipe.Way[^1];
            PipeEnd planned = isStart ? pipe.Start : pipe.End;
            BasementPipe next = _data.Find(p => p.IsBuried && p != pipe && p.Kind == pipe.Kind && p.IsReturn == pipe.IsReturn && !_joined.Contains(p) && (IsSame(p.Way[0], place) || IsSame(p.Way[^1], place)));
            List<Vector3> rest = next == null ? null : (IsSame(next.Way[0], place) ? next.Way : next.Way.Reverse()).ToList();
            if (next != null) {
                _joined.Add(next);
            }

            // Труба подошла к концу сверху экрана: кусок в перекрытии лёг бы на неё же
            bool isUnder = way[1].y + way[1].z > drawn.y + drawn.z + Pixel || end != PipeEnd.Ceiling;
            if (planned == PipeEnd.Ceiling && (next == null || next.Start == PipeEnd.Ceiling && next.End == PipeEnd.Ceiling)) {
                // Кабель поднялся из прибора прямо в потолок: его продолжение легло бы петлёй на тот же прибор
                bool isLift = pipe.Way.Length == 2 && (pipe.Start == PipeEnd.Device || pipe.End == PipeEnd.Device);
                Vector3 riser = rest?[^1] ?? place;
                if (isLift || Mathf.Abs(riser.x - drawn.x) < ShortShift) {
                    return isUnder ? PipeEnd.Riser : end;
                }

                LinkRiser(pipe, isUnder, drawn, riser);
                return end;
            }

            if (next == null) {
                return end;
            }

            AddHidden(next, Follow(drawn, rest), PipeEnd.Joint, IsSame(next.Way[0], place) ? next.End : next.Start);
            return end;
        }

        // Стояк дома остался на месте: от него к концу нарисованной трубы она идёт в перекрытии или в стене
        private void LinkRiser(BasementPipe pipe, bool isUnder, Vector3 drawn, Vector3 riser) {
            const float inSlab = 0.25f;
            // Вбок у самой чашки: на экране кусок выходит из неё, а не из середины трубы
            float slab = isUnder ? drawn.z : Mathf.Max(riser.z, drawn.z) + inSlab;
            Vector3 turn = new(riser.x, drawn.y, slab);
            AddHidden(pipe, new List<Vector3> { drawn, new(drawn.x, drawn.y, slab), turn, turn + Vector3.forward * inSlab }, PipeEnd.Ceiling, PipeEnd.Ceiling);
        }

        // Труба в земле начинается там, где кончилась нарисованная. Кусок, который на экране под ней, не нужен
        private static List<Vector3> Follow(Vector3 drawn, List<Vector3> rest) {
            float screen = drawn.y + drawn.z;
            for (int i = rest.Count - 1; i > 0; i--) {
                Vector3 from = rest[i - 1], to = rest[i];
                float low = Mathf.Min(from.y + from.z, to.y + to.z), high = Mathf.Max(from.y + from.z, to.y + to.z);
                if (Mathf.Abs(from.x - drawn.x) > Pixel * 2f || Mathf.Abs(to.x - drawn.x) > Pixel * 2f || screen < low || screen > high) {
                    continue;
                }

                Vector3 place = from;
                int axis = Mathf.Abs(from.y - to.y) > Mathf.Abs(from.z - to.z) ? 1 : 2;
                place[axis] += screen - from.y - from.z;
                return GetSteps(drawn, place).Concat(rest.Skip(i)).ToList();
            }

            return GetSteps(drawn, rest[0]).Concat(rest.Skip(1)).ToList();
        }

        // Вся в стене или закрыта другими трубами
        private void AddUnseen(BasementPipe pipe) {
            List<Vector3> way = pipe.Way.ToList();
            PipeEnd start = Attach(pipe.Start), end;
            way.Reverse();
            end = Attach(pipe.End);
            way.Reverse();
            AddHidden(pipe, way, start, end);

            PipeEnd Attach(PipeEnd planned) {
                if (planned != PipeEnd.Joint) {
                    return planned;
                }

                const float farthest = 3f;
                Vector3 place = way[0];
                List<Vector3> places = _pipes.Where(p => p.Kind == pipe.Kind && p.IsReturn == pipe.IsReturn).Select(p => GetNearest(p.Way, place, false)).Where(p => (p - place).magnitude < farthest).ToList();
                if (places.Count > 0) {
                    way.InsertRange(0, GetSteps(places.OrderBy(p => (p - place).sqrMagnitude).First(), place).SkipLast(1));
                }

                return planned;
            }
        }

        private void AddHidden(BasementPipe pipe, List<Vector3> way, PipeEnd start, PipeEnd end) => _pipes.Add(Create(pipe, way, start, end, true));

        private static BasementPipe Create(BasementPipe pipe, List<Vector3> way, PipeEnd start, PipeEnd end, bool isHidden) {
            // Одинаковые точки подряд не нужны, но кусок остаётся куском, даже если весь сжался в точку
            List<Vector3> points = way.Where((p, i) => i == 0 || !IsSame(p, way[i - 1])).ToList();
            if (points.Count == 1) {
                points.Add(points[0]);
            }

            return new BasementPipe { Kind = pipe.Kind, IsReturn = pipe.IsReturn, Thickness = pipe.Thickness, Way = points.ToArray(), Start = start, End = end, IsBuried = isHidden };
        }

        // Какому концу трубы в данных отвечает нарисованный
        private static bool IsStart(BasementPipe pipe, PipeEnd end, Vector3 drawn) {
            bool isStart = Fits(pipe.Start), isEnd = Fits(pipe.End);
            return isStart == isEnd ? (pipe.Way[0] - drawn).sqrMagnitude <= (pipe.Way[^1] - drawn).sqrMagnitude : isStart;

            // Стояк внутри ближней стены на рисунке уходит в саму стену
            bool Fits(PipeEnd planned) => planned == end || planned == PipeEnd.Ceiling && end == PipeEnd.Wall;
        }

        private static Vector3 GetNearest(List<Vector3Int> host, Vector3 point) => GetNearest(host.Select(p => (Vector3)p * Pixel).ToArray(), point, true);

        // На экране разные места бывают в одной точке, поэтому из них берётся ближайшее и по глубине
        private static Vector3 GetNearest(IReadOnlyList<Vector3> way, Vector3 point, bool isOnScreen) {
            const float depthCost = 0.001f;
            Vector3 found = way[0];
            float best = float.MaxValue;
            for (int i = 1; i < way.Count; i++) {
                Vector3 low = Vector3.Min(way[i - 1], way[i]), high = Vector3.Max(way[i - 1], way[i]), place = Vector3.Max(low, Vector3.Min(high, point));
                if (isOnScreen && low.x == high.x) {
                    int axis = high.y - low.y > high.z - low.z ? 1 : 2, other = 3 - axis;
                    place[axis] = Mathf.Clamp(point.y + point.z - low[other], low[axis], high[axis]);
                }

                Vector3 away = place - point;
                float cost = isOnScreen ? Mathf.Abs(away.x) + Mathf.Abs(away.y + away.z) + away.magnitude * depthCost : away.magnitude;
                if (cost < best) {
                    (best, found) = (cost, place);
                }
            }

            return found;
        }

        // Шаги вдоль осей. Если на экране это одна точка, хватает одного шага
        private static List<Vector3> GetSteps(Vector3 from, Vector3 to) {
            Vector3 side = new(to.x, from.y, from.z);
            float screen = to.y + to.z - from.y - from.z;
            // Сначала весь шаг по экрану, а разница в глубине на нём не видна
            return new List<Vector3> { from, side, side + Vector3.forward * screen, to };
        }

        private static bool IsSame(Vector3 one, Vector3 two) => (one - two).sqrMagnitude < Pixel * Pixel * 0.25f;
    }
}
