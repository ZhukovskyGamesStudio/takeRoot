using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Кабель, который на экране идёт отвесно, не ложится на чужую отвесную трубу и её кран, а чужая труба не встаёт в столбец над патрубком прибора:
    // они отходят вбок вместе со своей врезкой в лоток или магистраль.
    // Стояки одного места расходятся только при рисовании, поэтому место ищется по уже нарисованным трубам
    public class BasementColumns {
        private const int Size = 32;

        // Просвет до трубы и крана и общий кусок столбца, который ещё не считается, в пикселях
        private const int Gap = 2, Short = 6;

        private const float Near = 0.02f, InSpace = 2f / 32f;

        // Насколько отходит вбок
        private const float Step = 2f / 32f, Farthest = 2.5f, FarthestEntry = 1f;

        // Шаг вбок короче двух колен рисуется узлом из обрубков, а у ввода выпрямляется и длиннее
        private const float ShortStep = 12f / 32f, EntryStep = 19f / 32f;

        // И насколько поднимается, если на своей высоте не разойтись
        private static readonly float[] Lifts = { 0f, 0.25f, -0.25f, 0.5f, -0.5f, 0.75f, -0.75f };

        // Сдвиг одного кабеля меняет место соседнего
        private const int Rounds = 3;

        private readonly HousePlan _basement;
        private readonly HashSet<Vector2Int> _walls;
        private readonly bool _isOld;

        // Патрубки приборов и трубы над ними, в пикселях экрана
        private readonly List<(RectInt Area, bool IsHeat)> _flanges = new();
        private List<PipeColumn> _columns;

        public static void Spread(HousePlan basement) {
            BasementColumns columns = new(basement);
            for (int i = 0; i < Rounds && columns.LeaveAll(); i++) { }
        }

        private BasementColumns(HousePlan basement) {
            _basement = basement;
            _walls = basement.Walls.ToHashSet();
            _isOld = basement.IsApartments && !basement.IsTall;
            const int height = 3 * Size;
            foreach (FurniturePlan device in basement.Furniture.Where(BasementDevice.HasFlanges)) {
                bool isHeat = device.Type == FurnitureType.HeatSubstation;
                int radius = PipeSheet.GetRadius(isHeat ? PipeLook.Supply : PipeLook.Cold);
                _flanges.AddRange(BasementDevice.GetPipeFlanges(device).Select(p => (new RectInt(Mathf.RoundToInt(p.x * Size) - radius, Mathf.RoundToInt((p.y + p.z) * Size), radius * 2, height), isHeat)));
            }
        }

        private bool LeaveAll() {
            _columns = PipeTiler.GetColumns(_basement, PipeSheet.GetLooks(_basement));
            bool isMoved = false;
            foreach (PipeColumn column in _columns.Where(c => !c.IsTap && (IsOnFlange(c.Look, c.Area) || c.Look >= PipeLook.Cable && IsOnPipe(c.Look, c.Area))).ToList()) {
                isMoved |= Leave(column);
            }

            return isMoved;
        }

        // own — свои же куски стоят на прежнем месте, остальные кабели того же вида чужие
        private bool IsOnPipe(PipeLook look, RectInt area, float? own = null) => _columns.Any(c => (c.Look != look || own is { } x && Mathf.Abs(c.Area.center.x - x) > 1f) && c.Look != PipeLook.Tray && (c.IsTap || c.Area.height >= Short) && Mathf.Min(c.Area.yMax, area.yMax) - Mathf.Max(c.Area.yMin, area.yMin) > Short && c.Area.xMin < area.xMax + Gap && c.Area.xMax > area.xMin - Gap);

        private bool IsOnFlange(PipeLook look, RectInt area) => _flanges.Any(f => !(f.IsHeat ? look <= PipeLook.ReturnThin : look is PipeLook.Cold or PipeLook.ColdThin) && Mathf.Min(f.Area.yMax, area.yMax) - Mathf.Max(f.Area.yMin, area.yMin) > Short && f.Area.xMin < area.xMax + Gap && f.Area.xMax > area.xMin - Gap);

        private bool Leave(PipeColumn column) {
            if (FindRun(column) is not { } run) {
                return false;
            }

            (BasementPipe cable, int first, int last) = run;
            float x = cable.Way[first].x, drawn = column.Area.center.x / Size;
            bool isStart = first == 0, isEnd = last == cable.Way.Length - 1, isEntry = isStart && cable.Start == PipeEnd.Wall || isEnd && cable.End == PipeEnd.Wall;
            // Кабель у прибора никуда не сдвинуть
            if (isStart && cable.Start is (PipeEnd.Device or PipeEnd.Floor) || isEnd && cable.End is (PipeEnd.Device or PipeEnd.Floor)) {
                return false;
            }

            // До каких мест дальше шаг вбок и какой ещё можно нарисовать
            List<(float Place, float Shortest)> sides = new();
            if (!isStart) {
                sides.Add((cable.Way[first - 1].x, GetShortest(cable.Start, cable.Way.Take(first).All(p => p.x == cable.Way[0].x))));
            }

            if (!isEnd) {
                sides.Add((cable.Way[last + 1].x, GetShortest(cable.End, cable.Way.Skip(last + 1).All(p => p.x == cable.Way[^1].x))));
            }

            if (isEntry) {
                sides = sides.Select(s => (s.Place, EntryStep)).ToList();
            }

            for (float step = Step; step <= (isEntry ? FarthestEntry : Farthest); step += Step) {
                foreach (float shift in new[] { step, -step }) {
                    foreach (float lift in Lifts) {
                        if (sides.Any(s => Mathf.Abs(x + shift - s.Place) is var side && side > Near && side < s.Shortest) || GetWay(cable, first, last, shift, lift) is not { } way) {
                            continue;
                        }

                        // Кусок целиком: рисунок делит его на поворотах вглубь
                        IEnumerable<float> rows = way.Where(p => p.x == x + shift).Select(p => (p.y + p.z) * Size);
                        int low = Mathf.Min(Mathf.RoundToInt(rows.Min()), column.Area.yMin), high = Mathf.Max(Mathf.RoundToInt(rows.Max()), column.Area.yMax);
                        RectInt area = new(column.Area.x + Mathf.RoundToInt((x + shift - drawn) * Size), low, column.Area.width, high - low);
                        if (!IsOnFlange(column.Look, area) && !IsOnPipe(column.Look, area, column.Area.center.x) && TryMove(cable, first, last, shift, way)) {
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        // Стояк с коротким шагом при рисовании сразу встаёт на новое место
        private static float GetShortest(PipeEnd end, bool isAtEnd) => !isAtEnd ? ShortStep : end == PipeEnd.Ceiling ? 0f : end == PipeEnd.Wall ? EntryStep : ShortStep;

        // Кусок кабеля, который нарисован этим столбцом: при рисовании он мог чуть отойти
        private (BasementPipe, int, int)? FindRun(PipeColumn column) {
            const float moved = 0.6f;
            (BasementPipe, int, int)? found = null;
            float best = 0f;
            foreach (BasementPipe cable in _basement.Pipes.Where(p => !p.IsBuried && PipeSheet.GetLook(p, _isOld) == column.Look)) {
                for (int first = 0; first < cable.Way.Length - 1; first++) {
                    int last = first;
                    while (last + 1 < cable.Way.Length && cable.Way[last + 1].x == cable.Way[first].x) {
                        last++;
                    }

                    if (last == first) {
                        continue;
                    }

                    IEnumerable<float> rows = cable.Way.Skip(first).Take(last - first + 1).Select(p => (p.y + p.z) * Size);
                    float common = Mathf.Min(rows.Max(), column.Area.yMax) - Mathf.Max(rows.Min(), column.Area.yMin) - Mathf.Abs(cable.Way[first].x * Size - column.Area.center.x);
                    if (Mathf.Abs(cable.Way[first].x - column.Area.center.x / Size) < moved && common > best) {
                        (found, best) = ((cable, first, last), common);
                    }

                    first = last - 1;
                }
            }

            return found;
        }

        // Тот же путь, где кусок first..last сдвинут вбок, а всё, что висит на его высоте, поднято на lift
        private static Vector3[] GetWay(BasementPipe cable, int first, int last, float shift, float lift) {
            const float drop = 0.25f, highest = 5.6875f;
            Vector3[] way = cable.Way.Select((p, i) => i >= first && i <= last ? p + Vector3.right * shift : p).ToArray();
            int deep = Enumerable.Range(first, last - first).OrderByDescending(i => Mathf.Abs(way[i + 1].y - way[i].y)).First();
            float height = way[deep].z, raised = height + lift;
            if (lift == 0f) {
                return way;
            }

            if (way[deep].y == way[deep + 1].y || raised < BasementRouter.LowestAbove || raised > highest) {
                return null;
            }

            List<Vector3> lifted = new();
            for (int i = 0; i < way.Length; i++) {
                bool isEnd = i == 0 || i == way.Length - 1;
                if (way[i].z != height || isEnd && (i == 0 ? cable.Start : cable.End) == PipeEnd.Device) {
                    lifted.Add(way[i]);
                } else if (!isEnd) {
                    lifted.Add(way[i] + Vector3.forward * lift);
                } else {
                    // К лотку опускается прямо перед ним
                    Vector3 next = way[i == 0 ? 1 : i - 1];
                    if (next.x != way[i].x || next.z != height || Mathf.Abs(next.y - way[i].y) <= drop * 2f) {
                        return null;
                    }

                    Vector3 low = way[i] + Vector3.up * (drop * Mathf.Sign(next.y - way[i].y)), high = low + Vector3.forward * lift;
                    lifted.AddRange(i == 0 ? new[] { way[i], low, high } : new[] { high, low, way[i] });
                }
            }

            return lifted.ToArray();
        }

        private bool TryMove(BasementPipe cable, int first, int last, float shift, Vector3[] way) {
            Vector3 aside = Vector3.right * shift;
            Dictionary<BasementPipe, Vector3[]> moved = new() { [cable] = way };
            foreach (BasementPipe other in _basement.Pipes.Where(p => p != cable && !p.IsBuried && IsSame(p, cable))) {
                // Сам врезан в этот кусок, а не встретился с ним на лотке
                Vector3[] change = other.Way.ToArray();
                foreach ((PipeEnd end, int i, int next) in new[] { (other.Start, 0, 1), (other.End, other.Way.Length - 1, other.Way.Length - 2) }) {
                    if (end != PipeEnd.Joint || !IsOnRun(other.Way[i], cable.Way, first, last) || IsJoint(cable, other.Way[i])) {
                        continue;
                    }

                    if (other.Way[i].y != other.Way[next].y || other.Way[i].z != other.Way[next].z) {
                        return false;
                    }

                    change[i] += aside;
                    // Может оказаться и по другую сторону от него, но не вплотную
                    float side = Mathf.Abs(change[i].x - change[next].x);
                    if (side < Near || side < GetShortest(i == 0 ? other.End : other.Start, change.Where((p, j) => j != i).All(p => p.x == change[next].x))) {
                        return false;
                    }

                    moved[other] = change;
                }
            }

            foreach ((PipeEnd end, Vector3 from, Vector3 to) in new[] { (cable.Start, cable.Way[0], way[0]), (cable.End, cable.Way[^1], way[^1]) }) {
                if (end == PipeEnd.Joint && from != to && !Reach(cable, from, to, moved)) {
                    return false;
                }
            }

            // Врезанный в этот кусок остался бы на прежней высоте
            if (moved.Count > 1 && moved.Any(m => m.Key != cable && (IsLost(m.Key.Start, m.Value[0]) || IsLost(m.Key.End, m.Value[^1])))) {
                return false;
            }

            if (moved.Any(m => !IsFree(m.Key, m.Value))) {
                return false;
            }

            Vector3[] before = cable.Way;
            foreach ((BasementPipe pipe, Vector3[] change) in moved) {
                pipe.Way = BasementRouter.Clean(change);
            }

            foreach ((PipeEnd end, Vector3 from, Vector3 to) in new[] { (cable.Start, before[0], way[0]), (cable.End, before[^1], way[^1]) }) {
                if (end == PipeEnd.Ceiling && from != to) {
                    BasementRisers.Link(_basement, cable, from, to);
                } else if (end == PipeEnd.Wall && from != to) {
                    // Дальше он идёт в земле или в толще стены: этот кусок тянется следом
                    foreach (BasementPipe hidden in _basement.Pipes.Where(p => p.IsBuried && IsSame(p, cable))) {
                        if ((hidden.Way[^1] - from).magnitude < Near) {
                            hidden.Way = BasementRouter.Clean(hidden.Way.Append(to));
                        } else if ((hidden.Way[0] - from).magnitude < Near) {
                            hidden.Way = BasementRouter.Clean(hidden.Way.Prepend(to));
                        }
                    }
                }
            }

            return true;

            bool IsLost(PipeEnd end, Vector3 point) => end == PipeEnd.Joint && Mathf.Abs(point.x - way[Mathf.Min(first + 1, way.Length - 1)].x) < Near && !Enumerable.Range(1, way.Length - 1).Any(i => IsOn(point, way[i - 1], way[i])) && !moved.Any(m => m.Key != cable && m.Key.Thickness == PipeThickness.Big);
        }

        // Лоток, в который врезан кабель: врезка едет по нему, а его конец, если он был здесь, — следом
        private bool Reach(BasementPipe cable, Vector3 from, Vector3 to, Dictionary<BasementPipe, Vector3[]> moved) {
            foreach (BasementPipe host in _basement.Pipes.Where(p => p != cable && !p.IsBuried && IsSame(p, cable) && !moved.ContainsKey(p))) {
                for (int i = 1; i < host.Way.Length; i++) {
                    if (host.Way[i - 1].x == host.Way[i].x || !IsOn(from, host.Way[i - 1], host.Way[i])) {
                        continue;
                    }

                    if (IsOn(to, host.Way[i - 1], host.Way[i]) && (host.Way[i - 1] - from).magnitude > Near && (host.Way[i] - from).magnitude > Near) {
                        return true;
                    }

                    // Кроме этой врезки, на конце лотка может держаться ещё одна
                    if (host.Way.Length > 2 || host.Start != PipeEnd.Joint || host.End != PipeEnd.Joint) {
                        return false;
                    }

                    List<float> taps = _basement.Pipes.Where(p => p != cable && p != host && !p.IsBuried && IsSame(p, cable)).SelectMany(p => new[] { p.Way[0], p.Way[^1] }).Where(p => IsOn(p, host.Way[0], host.Way[1])).Select(p => p.x).Append(to.x).ToList();
                    if (taps.Max() - taps.Min() < Near) {
                        return false;
                    }

                    Vector3 low = new(taps.Min(), from.y, from.z), high = new(taps.Max(), from.y, from.z);
                    moved[host] = host.Way[0].x < host.Way[1].x ? new[] { low, high } : new[] { high, low };
                    return true;
                }
            }

            return false;
        }

        private static bool IsSame(BasementPipe a, BasementPipe b) => a.Kind == b.Kind && a.IsReturn == b.IsReturn;

        private static bool IsJoint(BasementPipe pipe, Vector3 point) => pipe.Start == PipeEnd.Joint && (pipe.Way[0] - point).magnitude < Near || pipe.End == PipeEnd.Joint && (pipe.Way[^1] - point).magnitude < Near;

        private static bool IsOnRun(Vector3 point, Vector3[] way, int first, int last) => Enumerable.Range(first, last - first).Any(i => IsOn(point, way[i], way[i + 1]));

        private static bool IsOn(Vector3 point, Vector3 from, Vector3 to) => BasementRisers.IsNear(point, point, from, to, Near);

        // Новое место не заденет труб, стен, проёмов и того, что висит на стене позади
        private bool IsFree(BasementPipe cable, Vector3[] way) {
            float radius = BasementSpace.GetRadius(cable.Kind, cable.Thickness);
            for (int i = 1; i < way.Length; i++) {
                Vector3 from = way[i - 1], to = way[i];
                if (Enumerable.Range(1, cable.Way.Length - 1).Any(j => cable.Way[j - 1] == from && cable.Way[j] == to)) {
                    continue;
                }

                if (from.x == to.x && !IsClear(from, to, cable.Way.OrderBy(p => (p - from).sqrMagnitude).First().x)) {
                    return false;
                }
            }

            if (GetCovered(_basement, way).Any(r => !GetCovered(_basement, cable.Way).Contains(r))) {
                return false;
            }

            // Где лоток и раньше шёл впритык, там он и остаётся
            return !_basement.Pipes.Any(p => !IsSame(p, cable) && !p.IsBuried && new[] { 0f, InSpace }.Any(gap => Hits(way, p, gap) && !Hits(cable.Way, p, gap)));

            bool Hits(Vector3[] own, BasementPipe pipe, float gap) => Enumerable.Range(1, own.Length - 1).Any(i => Enumerable.Range(1, pipe.Way.Length - 1).Any(j => BasementRisers.IsNear(own[i - 1], own[i], pipe.Way[j - 1], pipe.Way[j], radius + BasementSpace.GetRadius(pipe.Kind, pipe.Thickness) + gap)));
        }

        // before — где вдоль дома он шёл раньше: что было на его пути там, терпимо и здесь
        private bool IsClear(Vector3 from, Vector3 to, float before) {
            const float side = 6f / 32f;
            int low = Mathf.RoundToInt(Mathf.Min(from.y, to.y)), high = Mathf.RoundToInt(Mathf.Max(from.y, to.y));
            foreach (float x in new[] { from.x - side, from.x + side }) {
                for (int y = low; y <= high; y++) {
                    Vector2Int cell = new(Mathf.RoundToInt(x), y), old = new(Mathf.RoundToInt(before), y);
                    if (cell == old) {
                        continue;
                    }

                    // Спуск остаётся в своей стене или комнате, а под потолком нельзя только в шахту, на марш и вдоль внутри стены
                    bool isBad = low == high ? _walls.Contains(cell) != _walls.Contains(old) || _basement.GetRoom(cell) != _basement.GetRoom(old) || _basement.IsPassage(cell) : y < high && _walls.Contains(cell) && _walls.Contains(cell + Vector2Int.up);
                    if (isBad || _basement.GetRoom(cell) is { Type: RoomType.LiftShaft } || _basement.Stairs.Any(s => s.Area.Contains(cell) && !s.Area.Contains(old))) {
                        return false;
                    }
                }
            }

            return true;
        }

        // Двери, приборы, лампы и прочее на стенах, которые путь закрывает на экране
        public static HashSet<Rect> GetCovered(HousePlan basement, Vector3[] way, float side = 6f / 32f, bool hasLamps = true) {
            const float doorHeight = 4f;
            HashSet<Rect> covered = new();
            for (int i = 1; i < way.Length; i++) {
                float depth = Mathf.Min(way[i - 1].y, way[i].y);
                Rect piece = BasementRisers.GetScreen(way[i - 1], way[i], side);
                IEnumerable<Rect> doors = basement.Passages.Where(p => p.HasDoor && p.IsInHorizontalWall && p.Area.yMin > depth).Select(p => new Rect(p.Area.xMin - 0.5f, p.Area.yMin - 0.5f, p.Area.width, doorHeight));
                IEnumerable<Rect> items = basement.WallItems.Where(w => w.Position.y > depth && (hasLamps || w.Type != WallItemType.BasementLamp)).Select(w => (w.Position, Shape: WallItemShapes.Get(w.Type))).Select(w => new Rect(w.Position.x - 0.5f, w.Position.y - 0.5f + w.Shape.Bottom, w.Shape.Width, w.Shape.Height));
                IEnumerable<Rect> devices = basement.Furniture.Where(f => BasementDevice.HasFlanges(f) && f.Footprint.yMin > depth).Select(f => new Rect(f.Footprint.xMin - 0.5f, f.Footprint.yMin - 0.5f, f.Footprint.width, BasementDevice.GetDrawnTop(f)));
                covered.UnionWith(doors.Concat(items).Concat(devices).Where(r => r.Overlaps(piece)));
            }

            return covered;
        }
    }
}
