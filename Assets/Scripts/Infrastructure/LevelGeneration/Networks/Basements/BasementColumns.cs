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
        private const int Gap = 2, WideGap = 6, Short = 6;

        private const float Near = 0.02f, InSpace = 2f / 32f;

        // Насколько отходит вбок
        private const float Step = 2f / 32f, Farthest = 2.5f, FarthestEntry = 1f, FarthestInWall = 4f, EntryInWall = 0.6875f;

        // Шаг вбок короче двух колен рисуется узлом из обрубков, а у ввода выпрямляется и длиннее
        private const float ShortStep = 12f / 32f, EntryStep = 19f / 32f;

        // Выше уже потолок
        private const float Highest = 5.6875f;

        // И насколько поднимается, если на своей высоте не разойтись
        private static readonly float[] Lifts = { 0f, 0.25f, -0.25f, 0.5f, -0.5f, 0.75f, -0.75f };

        // Сдвиг одного кабеля меняет место соседнего
        private const int Rounds = 3, WallRounds = 2;

        // Сколько вещей труба закроет на экране, лишь бы выйти из стены
        private const int MostCovered = 3;

        // Короткий подход стояка к своему месту остаётся в стене, а сдвинутый заходит в неё только углом
        private const float ShortInWall = 3.6f, CornerInWall = 1.01f;

        private readonly HousePlan _basement;
        private readonly HashSet<Vector2Int> _walls;

        // Стены вглубь вместе с проёмами: над проёмом та же кладка
        private readonly HashSet<Vector2Int> _longWalls;
        private readonly bool _isOld;

        // Патрубки приборов и трубы над ними, в пикселях экрана
        private readonly List<(RectInt Area, bool IsHeat)> _flanges = new();
        private List<PipeColumn> _columns;
        private bool _hasLamps = true, _isLeavingWall;
        private int _newCovered, _leastCovered, _gap = Gap;

        // Где труба не встанет, сколько бы вещей она ни закрывала
        private readonly HashSet<(float Shift, float Lift)> _taken = new();

        public static void Spread(HousePlan basement) {
            BasementColumns columns = new(basement);
            for (int i = 0; i < Rounds && columns.LeaveAll(); i++) { }
        }

        // До расстановки ламп: те отойдут от сдвинутых труб сами
        public static List<BasementPipe> LeaveWalls(HousePlan basement) {
            Dictionary<BasementPipe, Vector3[]> before = basement.Pipes.ToDictionary(p => p, p => p.Way);
            BasementColumns columns = new(basement) { _hasLamps = false, _isLeavingWall = true };
            List<PipeColumn> all = null;
            for (int i = 0; i < WallRounds && columns.LeaveWalls(ref all); i++) { }

            return basement.Pipes.Where(p => !p.IsBuried && before.TryGetValue(p, out Vector3[] way) && way != p.Way).ToList();
        }

        private BasementColumns(HousePlan basement) {
            _basement = basement;
            _walls = basement.Walls.ToHashSet();
            _longWalls = basement.Passages.Where(p => !p.IsInHorizontalWall).SelectMany(p => p.Area.GetCells()).Concat(_walls).ToHashSet();
            _isOld = basement.IsApartments && !basement.IsTall;
            const int height = 3 * Size;
            foreach (FurniturePlan device in basement.Furniture.Where(BasementDevice.HasFlanges)) {
                bool isHeat = device.Type == FurnitureType.HeatSubstation;
                int radius = PipeSheet.GetRadius(isHeat ? PipeLook.Supply : PipeLook.Cold);
                _flanges.AddRange(BasementDevice.GetPipeFlanges(device).Select(p => (new RectInt(Mathf.RoundToInt(p.x * Size) - radius, Mathf.RoundToInt((p.y + p.z) * Size), radius * 2, height), isHeat)));
            }
        }

        // Вдоль внутри стены труба на рисунке обрывается и выныривает из торца: она отходит к грани
        private bool LeaveWalls(ref List<PipeColumn> all) {
            bool isAnyMoved = false;
            foreach ((BasementPipe pipe, int index) in _basement.Pipes.Where(p => !p.IsBuried).Select(p => (p, GetIndexInWall(p))).Where(p => p.Item2 > 0).ToList()) {
                // Сначала те, кому в стену незачем: место рядом с ней понадобится остальным
                if (TurnBeforeWall(pipe, index, ref all)) {
                    isAnyMoved = true;
                }
            }

            foreach (BasementPipe pipe in _basement.Pipes.Where(p => !p.IsBuried).ToList()) {
                int index = GetIndexInWall(pipe);
                if (index == 0) {
                    continue;
                }

                int first = index - 1, last = index;
                while (first > 0 && pipe.Way[first - 1].x == pipe.Way[index].x) {
                    first--;
                }

                while (last + 1 < pipe.Way.Length && pipe.Way[last + 1].x == pipe.Way[index].x) {
                    last++;
                }

                all ??= PipeTiler.GetColumns(_basement, PipeSheet.GetLooks(_basement));
                PipeColumn old = GetColumn(pipe, first, last);
                if (LeaveWall(pipe, first, last, all) || LeaveWallPartly(pipe, index, first, last, all)) {
                    isAnyMoved = true;
                    Renew(pipe, old, all);
                }
            }

            return isAnyMoved;
        }

        // Считать все столбцы заново долго
        private void Renew(BasementPipe pipe, PipeColumn old, List<PipeColumn> all) {
            all.RemoveAll(c => c.Look == old.Look && Mathf.Abs(c.Area.center.x - old.Area.center.x) <= 1f && c.Area.yMin < old.Area.yMax && c.Area.yMax > old.Area.yMin);
            all.AddRange(Enumerable.Range(1, pipe.Way.Length - 1).Where(i => pipe.Way[i - 1].x == pipe.Way[i].x).Select(i => GetColumn(pipe, i - 1, i)));
        }

        private int GetIndexInWall(BasementPipe pipe) => Enumerable.Range(1, pipe.Way.Length - 1).FirstOrDefault(i => GetLengthInWall(pipe, pipe.Way[i - 1], pipe.Way[i]) is var length && (length > ShortInWall || length > CornerInWall && IsTurnInWall(pipe, i)));

        // Поворот в толще стены: на рисунке колено сидит на её торце. Стояку деться некуда, он из этой стены и выходит, а кабель там незаметен
        private bool IsTurnInWall(BasementPipe pipe, int index) {
            if (IsCable(pipe) || pipe.Start == PipeEnd.Ceiling || pipe.End == PipeEnd.Ceiling) {
                return false;
            }

            return IsTurn(index - 1, index - 2) || IsTurn(index, index + 1);

            bool IsTurn(int at, int next) => next >= 0 && next < pipe.Way.Length && pipe.Way[next].x != pipe.Way[at].x && IsLongWall(Mathf.RoundToInt(pipe.Way[at].x), Mathf.RoundToInt(pipe.Way[at].y));
        }

        // Ветка, которая за поперечной стеной сворачивает к своей трубе, сворачивает ещё перед стеной: врезка едет по этой трубе следом
        private bool TurnBeforeWall(BasementPipe pipe, int index, ref List<PipeColumn> all) {
            Vector3[] before = pipe.Way;
            Vector3 from = before[index - 1], corner = before[index];
            if (IsCable(pipe) || pipe.End != PipeEnd.Joint || before.Length != index + 3 || before[index + 1].y != corner.y || before[index + 2].y != corner.y || before[index + 2].x != before[index + 1].x) {
                return false;
            }

            int column = Mathf.RoundToInt(corner.x), wall = Mathf.RoundToInt(corner.y), sign = corner.y > from.y ? 1 : -1;
            while (IsLongWall(column, wall)) {
                wall -= sign;
            }

            Vector3 aside = Vector3.up * (wall - corner.y), joint = before[^1] + aside;
            if (wall == Mathf.RoundToInt(corner.y) || (wall - from.y) * sign < 1f || !_basement.Pipes.Any(p => p != pipe && !p.IsBuried && IsSame(p, pipe) && IsOnRun(joint, p.Way, 0, p.Way.Length - 1))) {
                return false;
            }

            Vector3[] way = before.Select((p, i) => i < index ? p : p + aside).ToArray();
            // На нём самом никто не держится
            if (_basement.Pipes.Any(p => p != pipe && !p.IsBuried && IsSame(p, pipe) && (IsHeld(p, p.Start, p.Way[0]) || IsHeld(p, p.End, p.Way[^1]))) || !IsFree(pipe, way)) {
                return false;
            }

            int first = index - 1;
            while (first > 0 && way[first - 1].x == corner.x) {
                first--;
            }

            all ??= PipeTiler.GetColumns(_basement, PipeSheet.GetLooks(_basement));
            PipeColumn old = GetColumn(pipe, first, index);
            pipe.Way = way;

            // Освободившееся место делит с соседями поровну
            _columns = all;
            _gap = WideGap;
            _taken.Clear();
            PipeColumn moved = GetColumn(pipe, first, index);
            if (IsOnPipe(moved.Look, moved.Area, moved.Area.center.x)) {
                Leave(pipe, first, index, moved, false);
            }

            _gap = Gap;
            Renew(pipe, old, all);
            return true;

            bool IsHeld(BasementPipe other, PipeEnd end, Vector3 point) => end == PipeEnd.Joint && IsOnRun(point, before, 0, before.Length - 1) && !IsOnRun(point, way, 0, way.Length - 1) && !_basement.Pipes.Any(p => p != other && p != pipe && !p.IsBuried && IsSame(p, pipe) && IsOnRun(point, p.Way, 0, p.Way.Length - 1));
        }

        private PipeColumn GetColumn(BasementPipe pipe, int first, int last) {
            PipeLook look = PipeSheet.GetLook(pipe, _isOld);
            int radius = PipeSheet.GetRadius(look), middle = Mathf.RoundToInt(pipe.Way[first].x * Size);
            List<int> rows = pipe.Way.Skip(first).Take(last - first + 1).Select(p => Mathf.RoundToInt((p.y + p.z) * Size)).ToList();
            return new PipeColumn { Look = look, Area = new RectInt(middle - radius, rows.Min(), radius * 2, rows.Max() - rows.Min()) };
        }

        private bool LeaveWall(BasementPipe pipe, int first, int last, List<PipeColumn> all) {
            PipeColumn column = GetColumn(pipe, first, last);
            PipeLook look = column.Look;
            _taken.Clear();
            _columns = all;
            // Сначала место с просветом пошире. Кабель тонкий, ему хватит и узкого
            _gap = WideGap;
            bool isMoved = !IsCable(pipe) && Leave(pipe, first, last, column, false);
            _gap = Gap;
            _taken.Clear();
            bool isTight = IsOnPipe(look, column.Area, column.Area.center.x);
            // Закрыть щиток или вывеску лучше, чем идти в стене, а дверь и прибор нельзя
            for (_newCovered = 0; _newCovered <= MostCovered && !isMoved; _newCovered = _leastCovered) {
                _leastCovered = int.MaxValue;
                isMoved = Leave(pipe, first, last, column, false) || isTight && Leave(pipe, first, last, column, true);
            }

            _newCovered = 0;
            return isMoved;
        }

        // Двери по обе стороны от стены не дают сдвинуть весь прогон: он шагает вбок перед самой стеной или сразу за ней
        private bool LeaveWallPartly(BasementPipe pipe, int index, int first, int last, List<PipeColumn> all) {
            Vector3[] before = pipe.Way;
            Vector3 from = before[index - 1], to = before[index];
            float sign = Mathf.Sign(to.y - from.y), start = Mathf.Min(from.y, to.y), end = Mathf.Max(from.y, to.y);
            int column = Mathf.RoundToInt(from.x);
            List<int> cells = Enumerable.Range(Mathf.RoundToInt(start), Mathf.RoundToInt(end) - Mathf.RoundToInt(start) + 1).Where(y => IsLongWall(column, y)).ToList();
            List<int> lows = cells.Where(y => !cells.Contains(y - 1)).ToList(), highs = cells.Where(y => !cells.Contains(y + 1)).ToList();
            // Перед стеной дверь мешает и шагу: тогда он сразу за углом, по другую сторону поперечной
            foreach ((float place, int wall) in lows.Select(y => (y - 1f, y)).Concat(highs.Select(y => (y + 1f, y))).Concat(lows.Select(y => (y + 1f, y + 2))).Concat(highs.Select(y => (y - 1f, y - 2)))) {
                if (place <= start + 0.5f || place >= end - 0.5f || !cells.Contains(wall)) {
                    continue;
                }

                Vector3 step = new(from.x, place, from.z);
                pipe.Way = before.Take(index).Append(step).Append(step).Concat(before.Skip(index)).ToArray();
                // Стена впереди по ходу трубы — вбок уходит остаток, позади — начало
                bool isAhead = (wall - place) * sign > 0f;
                if (isAhead ? LeaveWall(pipe, index + 1, last + 2, all) : LeaveWall(pipe, first, index, all)) {
                    return true;
                }

                pipe.Way = before;
            }

            return false;
        }

        private bool IsLongWall(int x, int y) => _longWalls.Contains(new Vector2Int(x, y)) && (_longWalls.Contains(new Vector2Int(x, y - 1)) || _longWalls.Contains(new Vector2Int(x, y + 1)));

        // Сколько клеток труба идёт вглубь внутри продольной стены. Насквозь через поперечную не считается
        private float GetLengthInWall(BasementPipe pipe, Vector3 from, Vector3 to) {
            const float inside = 0.01f;
            if (from.x != to.x || from.z != to.z) {
                return 0f;
            }

            float radius = BasementSpace.GetRadius(pipe.Kind, pipe.Thickness) - inside, low = Mathf.Min(from.y, to.y), high = Mathf.Max(from.y, to.y), length = 0f;
            for (int y = Mathf.RoundToInt(low); y <= Mathf.RoundToInt(high); y++) {
                if (IsWall(from.x - radius) || IsWall(from.x + radius)) {
                    length += Mathf.Max(0f, Mathf.Min(high, y + 0.5f) - Mathf.Max(low, y - 0.5f));
                }

                bool IsWall(float x) => IsLongWall(Mathf.RoundToInt(x), y);
            }

            return length;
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
        private bool IsOnPipe(PipeLook look, RectInt area, float? own = null) => GetNear(look, area, own).Any();

        private IEnumerable<PipeColumn> GetNear(PipeLook look, RectInt area, float? own) => _columns.Where(c => (c.Look != look || own is { } x && Mathf.Abs(c.Area.center.x - x) > 1f) && c.Look != PipeLook.Tray && (c.IsTap || c.Area.height >= Short) && Mathf.Min(c.Area.yMax, area.yMax) - Mathf.Max(c.Area.yMin, area.yMin) > (_gap == Gap ? Short : Short * 2) && c.Area.xMin < area.xMax + _gap && c.Area.xMax > area.xMin - _gap);

        private bool IsOnFlange(PipeLook look, RectInt area) => _flanges.Any(f => !(f.IsHeat ? look <= PipeLook.ReturnThin : look is PipeLook.Cold or PipeLook.ColdThin) && Mathf.Min(f.Area.yMax, area.yMax) - Mathf.Max(f.Area.yMin, area.yMin) > Short && f.Area.xMin < area.xMax + Gap && f.Area.xMax > area.xMin - Gap);

        private bool Leave(PipeColumn column) {
            if (FindRun(column) is not { } run) {
                return false;
            }

            return Leave(run.Item1, run.Item2, run.Item3, column);
        }

        // isInWall — уходит из толщи стены: true, если соседство, которое было и на старом месте, терпимо
        private bool Leave(BasementPipe cable, int first, int last, PipeColumn column, bool? isInWall = null) {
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

            float farthest = isEntry ? isInWall == null ? FarthestEntry : EntryInWall : isInWall == null || _gap == WideGap ? Farthest : FarthestInWall;
            for (float step = Step; step <= farthest; step += isInWall != null && step >= 1f ? Step * 2f : Step) {
                foreach (float shift in new[] { step, -step }) {
                    // Дверь закроет и под самым потолком
                    if (isInWall != null && GetCovered(_basement, cable.Way[first..(last + 1)].Select(p => new Vector3(x + shift, p.y, Highest)).ToArray(), hasLamps: false).Any(IsDoor)) {
                        continue;
                    }

                    foreach (float lift in Lifts) {
                        if (isInWall != null && _taken.Contains((shift, lift)) || sides.Any(s => Mathf.Abs(x + shift - s.Place) is var side && side > Near && side < s.Shortest) || GetWay(cable, first, last, shift, lift) is not { } way) {
                            continue;
                        }

                        // Кусок целиком: рисунок делит его на поворотах вглубь
                        IEnumerable<float> rows = way.Where(p => p.x == x + shift).Select(p => (p.y + p.z) * Size);
                        int low = Mathf.Min(Mathf.RoundToInt(rows.Min()), column.Area.yMin), high = Mathf.Max(Mathf.RoundToInt(rows.Max()), column.Area.yMax);
                        RectInt area = new(column.Area.x + Mathf.RoundToInt((x + shift - drawn) * Size), low, column.Area.width, high - low);
                        if (isInWall != null && Enumerable.Range(1, way.Length - 1).Any(i => way[i].x == x + shift && GetLengthInWall(cable, way[i - 1], way[i]) > CornerInWall)) {
                            continue;
                        }

                        bool isOnPipe = IsOnPipe(column.Look, area, column.Area.center.x) && !(isInWall == true && GetNear(column.Look, area, column.Area.center.x).All(GetNear(column.Look, column.Area, column.Area.center.x).Contains));
                        if (IsOnFlange(column.Look, area) || isOnPipe || isInWall != null && (isStart && IsOnTee(cable, way[0], cable.Start) || isEnd && IsOnTee(cable, way[^1], cable.End))) {
                            continue;
                        }

                        // Над дверью шаг вбок не ложится на самую коробку
                        if (_gap == WideGap && Enumerable.Range(1, way.Length - 1).Any(i => way[i - 1].x != way[i].x && GetCovered(_basement, new[] { way[i - 1], way[i] }, WideGap * 2f / Size, false).Any(IsDoor))) {
                            continue;
                        }

                        int least = _leastCovered;
                        _leastCovered = int.MaxValue;
                        if (TryMove(cable, first, last, shift, way)) {
                            return true;
                        }

                        if (_leastCovered == int.MaxValue) {
                            _taken.Add((shift, lift));
                        }

                        _leastCovered = Mathf.Min(_leastCovered, least);
                    }
                }
            }

            return false;
        }

        // Врезка на новом месте не слипается с соседней
        private bool IsOnTee(BasementPipe pipe, Vector3 point, PipeEnd end) {
            const float apart = 0.5f;
            return end == PipeEnd.Joint && _basement.Pipes.Any(p => p != pipe && !p.IsBuried && IsSame(p, pipe) && (p.Start == PipeEnd.Joint && IsClose(p.Way[0]) || p.End == PipeEnd.Joint && IsClose(p.Way[^1])));

            bool IsClose(Vector3 other) => other.y == point.y && Mathf.Abs(other.z - point.z) < Near && Mathf.Abs(other.x - point.x) < apart;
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
            const float drop = 0.25f;
            Vector3[] way = cable.Way.Select((p, i) => i >= first && i <= last ? p + Vector3.right * shift : p).ToArray();
            int deep = Enumerable.Range(first, last - first).OrderByDescending(i => Mathf.Abs(way[i + 1].y - way[i].y)).First();
            float height = way[deep].z, raised = height + lift;
            if (lift == 0f) {
                return way;
            }

            if (way[deep].y == way[deep + 1].y || raised < BasementRouter.LowestAbove || raised > Highest) {
                return null;
            }

            // Прогон, разделённый на месте шага вбок: вторая половина остаётся на своей высоте со всеми врезками
            bool isAfter = first > 0 && cable.Way[first - 1] == cable.Way[first], isBefore = last + 1 < way.Length && cable.Way[last + 1] == cable.Way[last];
            if ((isAfter || isBefore) && Mathf.Abs(lift) < ShortStep) {
                return null;
            }

            // Поднятый хвост и опускается раньше: на экране он кончается там же, где кончался
            int fall = last;
            while (isAfter && lift > 0f && fall > first && way[fall].z != height) {
                fall--;
            }

            if (isAfter && lift > 0f && fall < last && way[fall].y > way[first].y && way[fall + 1].y == way[fall].y && way[fall + 1].z < height) {
                way[fall] += Vector3.down * lift;
                way[fall + 1] += Vector3.down * lift;
            }

            List<Vector3> lifted = new();
            for (int i = 0; i < way.Length; i++) {
                // Сначала поднимается, потом шагает вбок
                if (isAfter && i == first) {
                    lifted.Add(way[first - 1] + Vector3.forward * lift);
                } else if (isBefore && i == last + 1) {
                    lifted.Add(way[i] + Vector3.forward * lift);
                }

                bool isEnd = i == 0 || i == way.Length - 1;
                if (way[i].z != height || isAfter && i < first || isBefore && i > last || isEnd && (i == 0 ? cable.Start : cable.End) == PipeEnd.Device) {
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

            if (_basement.Pipes.Any(p => p != cable && !p.IsBuried && IsSame(p, cable) && !moved.ContainsKey(p) && (IsLeft(p, p.Start, p.Way[0]) || IsLeft(p, p.End, p.Way[^1])))) {
                return false;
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

            // Держался только на нём, а теперь висит
            bool IsLeft(BasementPipe pipe, PipeEnd end, Vector3 point) => end == PipeEnd.Joint && IsOnRun(point, cable.Way, 0, cable.Way.Length - 1) && !IsOnRun(point, way, 0, way.Length - 1) && !_basement.Pipes.Any(p => p != pipe && p != cable && !p.IsBuried && IsSame(p, cable) && IsOnRun(point, p.Way, 0, p.Way.Length - 1));

            bool IsLost(PipeEnd end, Vector3 point) => end == PipeEnd.Joint && Mathf.Abs(point.x - cable.Way[first].x - shift) < Near && !Enumerable.Range(1, way.Length - 1).Any(i => IsOn(point, way[i - 1], way[i])) && !moved.Any(m => m.Key != cable && m.Key.Thickness == PipeThickness.Big && IsOnRun(point, m.Value, 0, m.Value.Length - 1));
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

            // Где лоток и раньше шёл впритык, там он и остаётся
            (Vector3 low, Vector3 high) = GetBounds(way);
            if (_basement.Pipes.Any(p => !IsSame(p, cable) && !p.IsBuried && GetBounds(p.Way) is var other && BasementRisers.IsNear(low, high, other.Low, other.High, 1f) && Hits(way, p, InSpace) && new[] { 0f, InSpace }.Any(gap => Hits(way, p, gap) && !Hits(cable.Way, p, gap)))) {
                return false;
            }

            if (_isLeavingWall && _basement.Pipes.Any(p => !IsSame(p, cable) && !p.IsBuried && !IsCable(p) && IsBlurred(way, radius, p) && !IsBlurred(cable.Way, radius, p))) {
                return false;
            }

            HashSet<Rect> covered = GetCovered(_basement, way, hasLamps: _hasLamps);
            if (covered.Count > 0) {
                covered.ExceptWith(GetCovered(_basement, cable.Way, hasLamps: _hasLamps));
            }

            if (covered.Any(IsDoor) || covered.Any(IsDevice)) {
                return false;
            }

            if (covered.Count > _newCovered) {
                _leastCovered = Mathf.Min(_leastCovered, covered.Count);
            }

            return covered.Count <= _newCovered;

            bool Hits(Vector3[] own, BasementPipe pipe, float gap) => Enumerable.Range(1, own.Length - 1).Any(i => Enumerable.Range(1, pipe.Way.Length - 1).Any(j => BasementRisers.IsNear(own[i - 1], own[i], pipe.Way[j - 1], pipe.Way[j], radius + BasementSpace.GetRadius(pipe.Kind, pipe.Thickness) + gap)));
        }

        private static bool IsCable(BasementPipe pipe) => pipe.Kind is NetworkKind.LowVoltage or NetworkKind.Telecom;

        // На экране шаг вбок ложится на чужую лежачую трубу или фланец у потолка, а столбец проходит через чужое колено: не разобрать, чья труба куда повернула
        private static bool IsBlurred(Vector3[] way, float own, BasementPipe other) {
            const float flange = 0.25f;
            float radius = own + BasementSpace.GetRadius(other.Kind, other.Thickness);
            foreach ((PipeEnd end, Vector3 top) in new[] { (other.Start, other.Way[0]), (other.End, other.Way[^1]) }) {
                Rect area = BasementRisers.GetScreen(top, top + Vector3.back * flange, radius);
                if (end == PipeEnd.Ceiling && Enumerable.Range(1, way.Length - 1).Any(i => way[i - 1].x != way[i].x && IsOver(BasementRisers.GetScreen(way[i - 1], way[i], 0f), area))) {
                    return true;
                }
            }

            for (int i = 1; i < other.Way.Length; i++) {
                Vector3 from = other.Way[i - 1], to = other.Way[i];
                if (from.x == to.x) {
                    continue;
                }

                Rect lying = BasementRisers.GetScreen(from, to, radius), start = BasementRisers.GetScreen(from, from, radius), end = BasementRisers.GetScreen(to, to, radius);
                for (int j = 1; j < way.Length; j++) {
                    Rect piece = BasementRisers.GetScreen(way[j - 1], way[j], 0f);
                    if (way[j - 1].x != way[j].x ? IsOver(piece, lying) : IsOver(piece, start) || IsOver(piece, end)) {
                        return true;
                    }
                }
            }

            return false;

            bool IsOver(Rect piece, Rect area) => piece.xMin < area.xMax && piece.xMax > area.xMin && piece.yMin < area.yMax && piece.yMax > area.yMin;
        }

        private static (Vector3 Low, Vector3 High) GetBounds(Vector3[] way) {
            (Vector3 low, Vector3 high) = (way[0], way[0]);
            foreach (Vector3 point in way) {
                (low, high) = (Vector3.Min(low, point), Vector3.Max(high, point));
            }

            return (low, high);
        }

        private bool IsDoor(Rect area) => _basement.Passages.Any(p => p.HasDoor && p.IsInHorizontalWall && GetDoor(p) == area);

        private bool IsDevice(Rect area) => _basement.Furniture.Any(f => BasementDevice.HasFlanges(f) && GetDevice(f) == area);

        private static Rect GetDevice(FurniturePlan device) => new(device.Footprint.xMin - 0.5f, device.Footprint.yMin - 0.5f, device.Footprint.width, BasementDevice.GetDrawnTop(device));

        private static Rect GetDoor(PassagePlan passage) {
            const float height = 4f;
            return new Rect(passage.Area.xMin - 0.5f, passage.Area.yMin - 0.5f, passage.Area.width, height);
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
                    bool isOutside = _basement.GetRoom(cell) == null && !_walls.Contains(cell) && !_basement.IsPassage(cell);
                    if (isBad || isOutside || _basement.GetRoom(cell) is { Type: RoomType.LiftShaft } || _basement.Stairs.Any(s => s.Area.Contains(cell) && !s.Area.Contains(old))) {
                        return false;
                    }
                }
            }

            return true;
        }

        // Двери, приборы, лампы и прочее на стенах, которые путь закрывает на экране
        public static HashSet<Rect> GetCovered(HousePlan basement, Vector3[] way, float side = 6f / 32f, bool hasLamps = true) {
            HashSet<Rect> covered = new();
            for (int i = 1; i < way.Length; i++) {
                float depth = Mathf.Min(way[i - 1].y, way[i].y);
                Rect piece = BasementRisers.GetScreen(way[i - 1], way[i], side);
                IEnumerable<Rect> doors = basement.Passages.Where(p => p.HasDoor && p.IsInHorizontalWall && p.Area.yMin > depth).Select(GetDoor);
                IEnumerable<Rect> items = basement.WallItems.Where(w => w.Position.y > depth && (hasLamps || w.Type != WallItemType.BasementLamp)).Select(w => (w.Position, Shape: WallItemShapes.Get(w.Type))).Select(w => new Rect(w.Position.x - 0.5f, w.Position.y - 0.5f + w.Shape.Bottom, w.Shape.Width, w.Shape.Height));
                IEnumerable<Rect> devices = basement.Furniture.Where(f => BasementDevice.HasFlanges(f) && f.Footprint.yMin > depth).Select(GetDevice);
                covered.UnionWith(doors.Concat(items).Concat(devices).Where(r => r.Overlaps(piece)));
            }

            return covered;
        }
    }
}
