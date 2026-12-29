using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Раскладывает трубы на куски листа: прямые, колена, тройники, стыки, крепления, проходы сквозь стены и тени.
    // Ничего не растягивает, у полос только отрезает лишнее. Куски сшивает в сетки District/PipesView.cs
    public class PipeTiler {
        private const int Size = 32, Half = Size / 2, Ceiling = 6 * Size;

        // Через сколько крепления и раструбы, на сколько отступать от соседних деталей
        private const int SupportStep = 128, HangerStep = 96, SocketStep = 128, UprightStep = 72, Clearance = 15;

        // Длина сетки в клетках
        private const int GroupLength = 16;

        // Высота срезанной стены: что ниже, видно и на ней, что выше, гаснет вместе со стеной
        private const int CutHeight = 20;

        // Выше этого труба висит, ниже лежит у пола
        private const int LowHeight = 24;

        private class Path {
            public PipeLook Look;
            public List<Vector3Int> Points;
            public PipeEnd Start, End;
            public bool IsMerged;

            // Труба, в которую врезан конец
            public Host StartHost, EndHost;
            public int Radius => PipeSheet.GetRadius(Look);
        }

        private class Host {
            public Path Path;
            public PipeAxis Axis;
            public Vector3Int Point;
        }

        private readonly struct Run {
            public readonly Path Path;
            public readonly PipeAxis Axis;

            // Концы по возрастанию координаты
            public readonly Vector3Int Low, High;

            public Run(Path path, PipeAxis axis, Vector3Int from, Vector3Int to) {
                Path = path;
                Axis = axis;
                bool isForward = Get(from, axis) <= Get(to, axis);
                Low = isForward ? from : to;
                High = isForward ? to : from;
            }

            public int Length => Get(High, Axis) - Get(Low, Axis);
        }

        private readonly HousePlan _plan;
        private readonly bool _isCutWithWall;

        // Вместе с проёмами: над ними стена продолжается
        private readonly HashSet<Vector2Int> _walls;

        // Под этими клетками розетки и батареи: крепёж трубы на них не ставят
        private readonly HashSet<Vector2Int> _lowItems;
        private readonly List<Path> _paths = new();
        private readonly List<Run> _runs = new();
        private readonly List<PipePiece> _pieces = new();
        private readonly List<(PipePiece Piece, Path Path, Vector3Int Place)> _parts = new();

        // Где уже стоит колено, тройник или кран: креплению и раструбу там не место
        private readonly Dictionary<Path, List<Vector3Int>> _fittings = new();
        private readonly Dictionary<PipeGroup, (int Depth, List<RectInt> Rects)> _shadows = new(), _softShadows = new();
        private readonly Dictionary<Vector2Int, PipeGroup> _groups = new();

        private PipeTiler(HousePlan plan, bool isCutWithWall) {
            _plan = plan;
            _isCutWithWall = isCutWithWall;
            _walls = plan.Walls.Concat(plan.Passages.Where(p => p.IsInHorizontalWall).SelectMany(p => p.Area.GetCells())).ToHashSet();
            _lowItems = plan.WallItems.Where(i => WallItemShapes.Get(i.Type).Bottom < 1f).SelectMany(i => Enumerable.Range(0, WallItemShapes.Get(i.Type).Width).Select(x => i.Position + Vector2Int.right * x)).ToHashSet();
        }

        // isCutWithWall — у срезанной стены стояк срезан вместе с ней, а не просвечивает
        public static List<PipePiece> Lay(HousePlan plan, IEnumerable<(BasementPipe Pipe, PipeLook Look)> pipes, bool isCutWithWall = false) {
            PipeTiler tiler = new(plan, isCutWithWall);
            foreach ((BasementPipe pipe, PipeLook look) in pipes) {
                tiler.AddPath(pipe, look);
            }

            tiler.Merge();
            tiler.FindHosts();
            tiler.ShiftRisers();
            foreach (Path path in tiler._paths) {
                tiler._fittings[path] = new List<Vector3Int>();
            }

            foreach (Path path in tiler._paths) {
                tiler.LayPath(path);
            }

            tiler.AddSupports();
            if (!isCutWithWall) {
                tiler.RemoveCovered();
            }

            tiler.AddShadows(tiler._shadows, PipeSheet.Shadow);
            tiler.AddShadows(tiler._softShadows, PipeSheet.SoftShadow);
            return tiler._pieces.OrderByDescending(p => p.Depth).ThenBy(p => p.Rank).ToList();
        }

        private void AddPath(BasementPipe pipe, PipeLook look) {
            // Что ниже пола, показывает только линза
            if (pipe.Way.All(p => p.z < 0f)) {
                return;
            }

            List<Vector3Int> points = new();
            foreach (Vector3 point in pipe.Way) {
                Vector3Int next = Vector3Int.RoundToInt(new Vector3(point.x, point.y, Mathf.Clamp(point.z, 0f, Storeys.Height)) * Size);
                if (points.Count > 0 && points[^1] == next) {
                    continue;
                }

                // Продолжение прежнего куска
                if (points.Count > 1 && GetAxis(points[^2], points[^1]) == GetAxis(points[^1], next) && Vector3.Dot(points[^1] - points[^2], next - points[^1]) > 0f) {
                    points.RemoveAt(points.Count - 1);
                }

                points.Add(next);
            }

            if (pipe.End != PipeEnd.Joint) {
                StraightenJogs(points);
            }

            if (points.Count > 1) {
                points[0] = pipe.Start == PipeEnd.Wall ? LeaveWall(points[0], points[1]) : points[0];
                points[^1] = pipe.End == PipeEnd.Wall ? LeaveWall(points[^1], points[^2]) : points[^1];
                _paths.Add(new Path { Look = look, Points = points, Start = pipe.Start, End = pipe.End });
            }
        }

        // Шаг вглубь на пару пикселей ломает колено. Остаток трубы переносится в ту же глубину, на экране он там же
        private static void StraightenJogs(List<Vector3Int> points) {
            const int longest = 8;
            for (int i = 1; i < points.Count - 2; i++) {
                int jog = points[i + 1].y - points[i].y;
                if (GetAxis(points[i], points[i + 1]) != PipeAxis.Deep || Mathf.Abs(jog) > longest) {
                    continue;
                }

                points.RemoveAt(i);
                for (int j = i; j < points.Count; j++) {
                    points[j] += new Vector3Int(0, -jog, jog);
                }
            }
        }

        // Внутри стены трубы не видно, она кончается у гильзы
        private Vector3Int LeaveWall(Vector3Int point, Vector3Int next) {
            int axis = (int)GetAxis(point, next);
            if (axis == (int)PipeAxis.Up || !IsWall(point)) {
                return point;
            }

            point[axis] = GetCell(point[axis]) * Size + (next[axis] > point[axis] ? Half : -Half);
            if (axis == (int)PipeAxis.Deep && next.y > point.y && point.z <= LowHeight) {
                // Ближняя стена срезана: на экране труба у пола доходит до её края
                point.y -= point.z;
            }

            return point;
        }

        // Две трубы одного вида, которые встречаются концами, — одна труба
        private void Merge() {
            for (bool isChanged = true; isChanged;) {
                isChanged = false;
                foreach (IGrouping<Vector3Int, Path> meeting in _paths.SelectMany(p => new[] { (Point: p.Points[0], Path: p), (Point: p.Points[^1], Path: p) }).GroupBy(e => e.Point, e => e.Path).ToList()) {
                    List<Path> ends = meeting.ToList();
                    if (ends.Count != 2 || ends[0] == ends[1] || ends[0].Look != ends[1].Look || ends.Any(e => e.IsMerged) || FindHost(meeting.Key, ends[0], ends[1]) != null) {
                        continue;
                    }

                    if (ends[0].Points[^1] != meeting.Key) {
                        Reverse(ends[0]);
                    }

                    if (ends[1].Points[0] != meeting.Key) {
                        Reverse(ends[1]);
                    }

                    List<Vector3Int> points = ends[0].Points;
                    bool isStraight = GetAxis(points[^2], points[^1]) == GetAxis(ends[1].Points[0], ends[1].Points[1]);
                    points.RemoveAt(points.Count - 1);
                    points.AddRange(isStraight ? ends[1].Points.Skip(1) : ends[1].Points);
                    ends[0].End = ends[1].End;
                    ends[1].IsMerged = true;
                    isChanged = true;
                }

                _paths.RemoveAll(p => p.IsMerged);
            }
        }

        private static void Reverse(Path path) {
            path.Points.Reverse();
            (path.Start, path.End) = (path.End, path.Start);
        }

        private void FindHosts() {
            foreach (Path path in _paths) {
                path.StartHost = path.Start == PipeEnd.Joint ? FindHost(path.Points[0], path) : null;
                path.EndHost = path.End == PipeEnd.Joint ? FindHost(path.Points[^1], path) : null;
            }

            foreach (Path path in _paths) {
                SkipOffset(path, path.StartHost);
                SkipDrop(path, path.StartHost);
                path.Points.Reverse();
                SkipOffset(path, path.EndHost);
                SkipDrop(path, path.EndHost);
                path.Points.Reverse();
            }
        }

        // Стояк отходит от магистрали чуть вперёд, чтобы обойти соседние. На экране конец этого выноса пришёлся бы на чужую трубу,
        // поэтому стояк рисуется прямо от своей
        private static void SkipOffset(Path path, Host host) {
            const int maxOffset = 24;
            List<Vector3Int> points = path.Points;
            if (host == null || points.Count < 3 || GetAxis(points[1], points[2]) != PipeAxis.Up || GetAxis(points[0], points[1]) != PipeAxis.Deep) {
                return;
            }

            int offset = points[0].y - points[1].y;
            if (offset is > 0 and <= maxOffset) {
                points[1] += Vector3Int.forward * offset;
                points.RemoveAt(0);
            }
        }

        // Короткий опуск на магистраль, идущую вглубь, на экране лежит на ней же: колено не помещается до тройника.
        // Поэтому отвод входит в магистраль сбоку
        private void SkipDrop(Path path, Host host) {
            const int maxDrop = 48;
            List<Vector3Int> points = path.Points;
            if (host is not { Axis: PipeAxis.Deep } || points.Count < 3 || GetAxis(points[0], points[1]) != PipeAxis.Up || GetAxis(points[1], points[2]) != PipeAxis.Across || GetLength(points[0], points[1]) > maxDrop) {
                return;
            }

            // Место на магистрали, которое на экране вровень с отводом
            Vector3Int place = host.Point + Vector3Int.up * (points[1].z - points[0].z);
            if (IsWall(place) || IsWall(place + Vector3Int.up * Clearance)) {
                // Там магистраль уже ушла в стену
                return;
            }

            for (int i = 1; i < host.Path.Points.Count; i++) {
                Vector3Int low = Vector3Int.Min(host.Path.Points[i - 1], host.Path.Points[i]), high = Vector3Int.Max(host.Path.Points[i - 1], host.Path.Points[i]);
                if (GetAxis(low, high) == PipeAxis.Deep && Mathf.Abs(low.x - place.x) <= 2 && low.y + Clearance <= place.y && high.y - Clearance >= place.y) {
                    points.RemoveAt(0);
                    host.Point = place;
                    return;
                }
            }
        }

        // Труба под потолком пришла к зрителю и ушла вверх. На экране стояк лёг бы на неё же и читался обрубком,
        // поэтому перед подъёмом она делает шаг в сторону
        private void ShiftRisers() {
            const int shift = 22, clearance = 14;
            foreach (Path path in _paths) {
                foreach (bool isEnd in new[] { true, false }) {
                    List<Vector3Int> points = path.Points;
                    if (!isEnd) {
                        points.Reverse();
                    }

                    int last = points.Count - 1;
                    bool isRiser = (isEnd ? path.End : path.Start) == PipeEnd.Ceiling && last >= 2 && GetAxis(points[last - 1], points[last]) == PipeAxis.Up && points[last].z > points[last - 1].z;
                    if (isRiser && GetAxis(points[last - 2], points[last - 1]) == PipeAxis.Deep && points[last - 2].y > points[last - 1].y) {
                        foreach (int side in new[] { shift, -shift }) {
                            Vector3Int place = points[last - 1] + Vector3Int.right * side;
                            if (!IsWall(place) && !_paths.Any(p => p != path && IsAcross(p, place))) {
                                points[last] += Vector3Int.right * side;
                                points.Insert(last, place);
                                break;
                            }
                        }
                    }

                    if (!isEnd) {
                        points.Reverse();
                    }
                }
            }

            // Рядом с этим местом под потолком висит другая труба
            static bool IsAcross(Path other, Vector3Int place) {
                for (int i = 1; i < other.Points.Count; i++) {
                    Vector3Int low = Vector3Int.Min(other.Points[i - 1], other.Points[i]), high = Vector3Int.Max(other.Points[i - 1], other.Points[i]);
                    if (high.z > LowHeight * 2 && place.x > low.x - clearance && place.x < high.x + clearance && place.y > low.y - Size && place.y < high.y + Size) {
                        return true;
                    }
                }

                return false;
            }
        }

        // Опуск к магистрали закрыт этой же трубой, которая пришла к нему под потолком от зрителя
        private static bool IsHidden(List<Vector3Int> points, int i) {
            if (GetAxis(points[i], points[i + 1]) != PipeAxis.Up) {
                return false;
            }

            bool isTopFirst = points[i].z > points[i + 1].z;
            int top = isTopFirst ? i : i + 1, next = isTopFirst ? i - 1 : i + 2;
            return next >= 0 && next < points.Count && GetAxis(points[top], points[next]) == PipeAxis.Deep && points[top].y - points[next].y >= GetLength(points[i], points[i + 1]);
        }

        // Труба, в которую врезается конец другой
        private Host FindHost(Vector3Int point, params Path[] except) {
            const int near = 2;
            Host found = null;
            foreach (Path path in _paths) {
                for (int i = 1; i < path.Points.Count && !path.IsMerged && !except.Contains(path); i++) {
                    if (!IsNear(path.Points[i - 1].x, path.Points[i].x, point.x)) {
                        continue;
                    }

                    Vector3Int low = Vector3Int.Min(path.Points[i - 1], path.Points[i]), high = Vector3Int.Max(path.Points[i - 1], path.Points[i]);
                    bool isOn = point.x >= low.x - near && point.x <= high.x + near && point.y >= low.y - near && point.y <= high.y + near && point.z >= low.z - near && point.z <= high.z + near;
                    if (isOn && (found == null || path.Radius > found.Path.Radius)) {
                        found = new Host { Path = path, Axis = GetAxis(path.Points[i - 1], path.Points[i]), Point = point };
                    }
                }
            }

            return found;

            // Почти все трубы далеко, их отбрасываем сразу
            static bool IsNear(int from, int to, int x) => x >= Mathf.Min(from, to) - near && x <= Mathf.Max(from, to) + near;
        }

        private void LayPath(Path path) {
            List<Vector3Int> points = path.Points;
            int last = points.Count - 1, bend = PipeSheet.GetBend(path.Look);
            // Настолько соседние колена могут заходить друг на друга
            const int squeeze = 2;
            // Сколько отрезать от начала и конца каждого куска под колено
            int[] starts = new int[last], ends = new int[last];
            for (int i = 1; i < last; i++) {
                PipeAxis before = GetAxis(points[i - 1], points[i]), after = GetAxis(points[i], points[i + 1]);
                bool isSmooth = GetFree(i - 1) + squeeze >= bend && GetFree(i) + squeeze >= bend;
                if (IsStep(i) || IsStep(i - 1)) {
                    // Лежак опустился на ступеньку: её закрывает один раструб
                    if (IsStep(i)) {
                        AddPart(path, (points[i] + points[i + 1]) / 2, PipeSheet.GetPart(PipePart.Joint, before), PipeRank.Joint);
                    }

                    Mark(path, points[i]);
                } else {
                    int cut = AddTurn(path, points[i], points[i - 1] - points[i], points[i + 1] - points[i], before, after, isSmooth);
                    ends[i - 1] = starts[i] = cut;
                    AddSockets(path, points[i], points[i - 1], before, cut);
                    AddSockets(path, points[i], points[i + 1], after, cut);
                }
            }

            starts[0] = AddEnd(path, points[0], points[1], path.Start, path.StartHost, IsHidden(points, 0));
            ends[last - 1] = AddEnd(path, points[last], points[last - 1], path.End, path.EndHost, IsHidden(points, last - 1));
            for (int i = 0; i < last; i++) {
                PipeAxis axis = GetAxis(points[i], points[i + 1]);
                if (IsStep(i)) {
                    continue;
                }

                Vector3Int step = GetStep(points[i], points[i + 1]);
                Vector3Int from = points[i] + step * starts[i], to = points[i + 1] - step * ends[i];
                if (IsHidden(points, i)) {
                    continue;
                }

                AddHoles(path, axis, points[i], points[i + 1]);
                // Стояк внутри стены: отвод к нему виден только до её грани
                from = IsInsideWall(from) ? LeaveWall(from, to) : from;
                to = IsInsideWall(to) ? LeaveWall(to, from) : to;
                if (Vector3.Dot(to - from, step) <= 0f) {
                    continue;
                }

                Run run = new(path, axis, from, to);
                _runs.Add(run);
                AddRun(run);
                AddShadow(new Run(path, axis, points[i], points[i + 1]));
            }

            AddTaps(path);

            // Половина куска, если на другом его конце тоже колено
            int GetFree(int i) => GetLength(points[i], points[i + 1]) / (i > 0 && i < last - 1 ? 2 : 1);

            // Труба опускается меньше, чем на свою толщину
            bool IsStep(int i) => i > 0 && i < last - 1 && GetLength(points[i], points[i + 1]) < path.Radius * 2 && GetAxis(points[i - 1], points[i]) == GetAxis(points[i + 1], points[i + 2]);
        }

        // Возвращает, сколько трубы занял поворот
        private int AddTurn(Path path, Vector3Int point, Vector3Int toFirst, Vector3Int toSecond, PipeAxis first, PipeAxis second, bool isSmooth) {
            Mark(path, point);
            if (first == second) {
                return 0;
            }

            int bend = PipeSheet.GetBend(path.Look);
            if (first != PipeAxis.Across && second != PipeAxis.Across) {
                Vector3Int deep = first == PipeAxis.Deep ? toFirst : toSecond, up = first == PipeAxis.Up ? toFirst : toSecond;
                bool isDeepUp = deep.y > 0, isUp = up.z > 0;
                if (isDeepUp == isUp) {
                    AddPart(path, point, isUp ? PipePart.CapBottom : PipePart.CapTop, PipeRank.Elbow);
                    return 0;
                }

                AddPart(path, point, isUp ? PipePart.TurnUp : PipePart.TurnDown, PipeRank.Elbow);
                return isSmooth ? Mathf.Max(bend, 6) : 0;
            }

            if (!isSmooth || bend == 0) {
                AddPart(path, point, PipePart.CapTop, PipeRank.Elbow);
                return 0;
            }

            PipeAxis upright = first == PipeAxis.Across ? second : first;
            Vector3Int level = first == PipeAxis.Across ? toFirst : toSecond, other = first == PipeAxis.Across ? toSecond : toFirst;
            AddPart(path, point, (upright == PipeAxis.Up ? PipePart.ElbowUp : PipePart.ElbowDeep) + (level.x > 0 ? 0 : 1) + (other.y + other.z > 0 ? 0 : 2), PipeRank.Elbow);
            return bend;
        }

        // Колено раструбной трубы надето на соседние куски
        private void AddSockets(Path path, Vector3Int point, Vector3Int next, PipeAxis axis, int cut) {
            const int length = 4;
            if (PipeSheet.HasSockets(path.Look) && GetLength(point, next) >= (cut + length) * 2) {
                AddPart(path, point + GetStep(point, next) * (cut + 1), PipeSheet.GetPart(PipePart.Joint, axis), PipeRank.Joint);
            }
        }

        // Возвращает, сколько трубы не рисовать у этого конца
        private int AddEnd(Path path, Vector3Int point, Vector3Int next, PipeEnd end, Host host, bool isHidden) {
            PipeAxis axis = GetAxis(point, next);
            Mark(path, point);
            switch (end) {
                case PipeEnd.Ceiling:
                    AddPart(path, point, PipePart.CeilingHole, PipeRank.Joint);
                    return 0;
                case PipeEnd.Floor:
                    AddPart(path, point, PipePart.FloorHole, PipeRank.Joint);
                    return 0;
                case PipeEnd.Wall:
                    AddHole(path, axis, point, GetStep(next, point));
                    return 0;
                case PipeEnd.Device:
                    AddPart(path, point, PipeSheet.GetPart(PipePart.Joint, axis), PipeRank.Joint);
                    return 0;
            }

            if (path.Look == PipeLook.Tray && axis == PipeAxis.Across && host?.Path.Look != PipeLook.Tray) {
                // Кабель уходит из лотка в отвод, а сам лоток кончился
                AddPart(path, point, next.x > point.x ? PipePart.PlugLeft : PipePart.PlugRight, PipeRank.Joint);
                return 0;
            }

            if (host == null && isHidden) {
                return 0;
            }

            if (host == null) {
                bool isPlug = (PipeSheet.HasSockets(path.Look) || path.Look == PipeLook.Tray) && axis == PipeAxis.Across;
                AddPart(path, point, isPlug ? next.x > point.x ? PipePart.PlugLeft : PipePart.PlugRight : PipeSheet.GetPart(PipePart.Joint, axis), PipeRank.Joint);
                return 0;
            }

            Mark(host.Path, host.Point);
            if (axis == host.Axis) {
                AddPart(path, point, PipeSheet.GetPart(PipePart.Joint, axis), PipeRank.Joint);
                return 0;
            }

            if (axis == PipeAxis.Deep && next.y > point.y && IsWall(next) && GetLength(point, next) < Size) {
                // Отвод сразу уходит в стену за магистралью, его не видно
                return GetLength(point, next);
            }

            // Отвод начинается от стенки толстой трубы
            const int socketShift = 4;
            int cut = host.Path.Radius - 1;
            AddPart(host.Path, host.Point, PipeSheet.GetPart(PipePart.Tee, host.Axis), PipeRank.Tee);
            if (isHidden) {
                return cut;
            }

            AddPart(path, point + GetStep(point, next) * (cut + (PipeSheet.HasSockets(path.Look) ? socketShift : 1)), PipeSheet.GetPart(PipePart.Joint, axis), PipeRank.Joint);
            return cut;
        }

        // Кран на отводе, пока он не ушёл в потолок, и задвижка у оборудования
        private void AddTaps(Path path) {
            const int fromJoint = 24, fromMain = 34, tapLength = 48, fromDevice = 26, gateLength = 52;
            bool isWater = path.Look is >= PipeLook.SupplyThin and <= PipeLook.HotThin or PipeLook.SupplyMiddle or PipeLook.ReturnMiddle;
            if (isWater && (path.StartHost ?? path.EndHost) != null && path.Look is not (PipeLook.Cold or PipeLook.Hot)) {
                List<Vector3Int> points = path.StartHost != null ? path.Points : Enumerable.Reverse(path.Points).ToList();
                for (int i = 1; i < Mathf.Min(points.Count, 3); i++) {
                    PipeAxis axis = GetAxis(points[i - 1], points[i]);
                    if (IsHidden(points, i - 1) && i + 1 < points.Count) {
                        // Кран ставят там, где до него дотянуться: на открытом куске перед магистралью
                        Vector3Int open = points[i] + Vector3Int.down * (GetLength(points[i - 1], points[i]) + fromMain);
                        if (open.y > points[i + 1].y + fromJoint && !IsWall(open)) {
                            AddTap(PipeAxis.Deep, open);
                        }

                        break;
                    }

                    if (axis != PipeAxis.Deep && GetLength(points[i - 1], points[i]) >= tapLength && !IsWall(points[i - 1] + GetStep(points[i - 1], points[i]) * fromJoint)) {
                        Vector3Int place = points[i - 1] + GetStep(points[i - 1], points[i]) * fromJoint;
                        AddTap(axis, place);
                        break;
                    }
                }
            }

            if (path.Look > PipeLook.Return) {
                return;
            }

            foreach ((PipeEnd end, Vector3Int point, Vector3Int next) in new[] { (path.Start, path.Points[0], path.Points[1]), (path.End, path.Points[^1], path.Points[^2]) }) {
                if (end == PipeEnd.Device && GetAxis(point, next) == PipeAxis.Across && GetLength(point, next) >= gateLength) {
                    Vector3Int place = point + GetStep(point, next) * fromDevice;
                    Add(PipeSheet.Gate, ToScreen(place) - new Vector2Int(PipeSheet.Gate.width / 2, PipeSheet.GateAxis), place, PipeRank.Tap);
                    Mark(path, place);
                }
            }

            void AddTap(PipeAxis axis, Vector3Int place) {
                RectInt source = axis == PipeAxis.Across ? PipeSheet.LevelTap : PipeSheet.UprightTap;
                Add(source, ToScreen(place) - new Vector2Int(source.width, source.height) / 2, place, PipeRank.Tap);
                Mark(path, place);
            }
        }

        private void AddRun(Run run) {
            PipeLook look = run.Path.Look;
            switch (run.Axis) {
                case PipeAxis.Across: {
                    for (int x = run.Low.x; x < run.High.x;) {
                        int from = GetRemainder(x, PipeSheet.LongStrip), next = Mathf.Min(run.High.x, x + PipeSheet.LongStrip - from);
                        Vector3Int place = new(x, run.Low.y, run.Low.z);
                        PipeGroup group = GetGroup(place);
                        // Кусок не длиннее своей сетки
                        for (int cell = GetCell(x) + 1; cell * Size - Half < next; cell++) {
                            if (!GetGroup(new Vector3Int(cell * Size, place.y, place.z)).Equals(group)) {
                                next = cell * Size - Half;
                            }
                        }

                        Add(PipeSheet.GetStrip(look, run.Axis, from, next - x), ToScreen(place) - new Vector2Int(0, PipeSheet.Cell / 2), place, PipeRank.Run);
                        x = next;
                    }

                    break;
                }
                case PipeAxis.Deep: {
                    // По клеткам: у каждой своя глубина
                    for (int y = run.Low.y; y < run.High.y;) {
                        int next = Mathf.Min(run.High.y, GetCell(y) * Size + Half);
                        Vector3Int cell = new(run.Low.x, GetCell(y) * Size, 0);
                        if (IsWall(cell) && (IsWall(cell + Vector3Int.up * Size) || IsWall(cell + Vector3Int.down * Size))) {
                            // Идёт внутри боковой стены
                            y = next;
                            continue;
                        }

                        AddUpright(look, run.Axis, new Vector3Int(run.Low.x, next, run.Low.z), y + run.Low.z, next + run.Low.z);
                        y = next;
                    }

                    break;
                }
                default:
                    if (IsInsideWall(run.Low)) {
                        return;
                    }

                    int cut = Mathf.Clamp(CutHeight, run.Low.z, run.High.z);
                    Vector3Int above = new(run.Low.x, run.Low.y, cut + 1);
                    AddUpright(look, run.Axis, run.Low, run.Low.y + run.Low.z, run.Low.y + cut);
                    AddUpright(look, run.Axis, above, run.Low.y + cut, run.Low.y + run.High.z);
                    if (_isCutWithWall && run.Low.z < cut && cut < run.High.z) {
                        AddPart(run.Path, new Vector3Int(run.Low.x, run.Low.y, cut), PipePart.CutTop, PipeRank.Clamp);
                    }

                    break;
            }

            AddRunJoints(run);
        }

        // Отвесный на экране кусок от low до high
        private void AddUpright(PipeLook look, PipeAxis axis, Vector3Int place, int low, int high) {
            while (high > low) {
                int from = GetRemainder(-high, PipeSheet.TallStrip), length = Mathf.Min(high - low, PipeSheet.TallStrip - from);
                Add(PipeSheet.GetStrip(look, axis, from, length), new Vector2Int(place.x - PipeSheet.Cell / 2, high - length), place, PipeRank.Run);
                high -= length;
            }
        }

        // Раструбы между трубами и ревизия на стояке
        private void AddRunJoints(Run run) {
            const int cleanoutHeight = 44, cleanoutLength = 80;
            Path path = run.Path;
            if (PipeSheet.HasRings(path.Look)) {
                AddRings(run);
            }

            if (!PipeSheet.HasSockets(path.Look)) {
                return;
            }

            if (run.Axis == PipeAxis.Up && path.Radius == 4 && run.Length >= cleanoutLength) {
                Vector3Int place = new(run.Low.x, run.Low.y, Mathf.Max(cleanoutHeight, run.Low.z + Clearance * 2));
                AddPart(path, place, PipePart.Cleanout, PipeRank.Joint);
                Mark(path, place);
            }

            int step = run.Axis == PipeAxis.Up ? Size * 3 : SocketStep;
            foreach (Vector3Int place in GetPlaces(run, step, run.Axis == PipeAxis.Up ? Size * 3 + Half : Size)) {
                AddPart(path, place, PipeSheet.GetPart(PipePart.Joint, run.Axis), PipeRank.Joint);
                Mark(path, place);
            }
        }

        // Метки подачи и обратки стоят вразбежку и не попадают под крепления
        private void AddRings(Run run) {
            const int step = 384, supply = 128, back = 256, shortest = 64;
            List<Vector3Int> places = GetPlaces(run, step, PipeSheet.IsReturn(run.Path.Look) ? back : supply).ToList();
            if (places.Count == 0 && run.Length >= shortest) {
                Vector3Int place = run.Low;
                place[(int)run.Axis] += run.Length / 3;
                if (!IsWall(place)) {
                    places.Add(place);
                }
            }

            places.ForEach(p => AddPart(run.Path, p, PipeSheet.GetPart(PipePart.Ring, run.Axis), PipeRank.Elbow));
        }

        // Места через равный шаг там, где труба свободна
        private IEnumerable<Vector3Int> GetPlaces(Run run, int step, int shift, bool isFreeOnly = true) {
            int low = Get(run.Low, run.Axis), high = Get(run.High, run.Axis);
            for (int at = low + GetRemainder(shift - low, step); at < high; at += step) {
                Vector3Int place = run.Low;
                place[(int)run.Axis] = at;
                if (at - low >= Clearance && high - at >= Clearance && !IsWall(place) && !IsAtLowItem(place) && (!isFreeOnly || _fittings[run.Path].All(f => (f - place).sqrMagnitude >= Clearance * Clearance))) {
                    yield return place;
                }
            }
        }

        private bool IsAtLowItem(Vector3Int place) => place.z < Size && FindWall(place) is { } wall && _lowItems.Contains(new Vector2Int(GetCell(place.x), wall));

        private void AddSupports() {
            // На стене хомуты соседних труб сидят на общей стойке
            foreach (var column in _runs.Where(r => r.Axis == PipeAxis.Across && IsOnWall(r)).SelectMany(r => GetPlaces(r, SupportStep, SupportStep / 2).Select(p => (Place: p, r.Path)))
                         .GroupBy(s => (s.Place.x, FindWall(s.Place)))) {
                const int maxGap = 52, railOut = 5;
                List<(Vector3Int Place, Path Path)> supports = column.OrderBy(s => s.Place.z).ToList();
                for (int i = 0; i < supports.Count;) {
                    int end = i + 1;
                    while (end < supports.Count && supports[end].Place.z - supports[end - 1].Place.z <= maxGap) {
                        end++;
                    }

                    List<(Vector3Int Place, Path Path)> cluster = supports.GetRange(i, end - i);
                    cluster.ForEach(s => AddPart(s.Path, s.Place, PipePart.Clamp, PipeRank.Clamp));
                    if (cluster.Count > 1) {
                        Vector3Int back = cluster.OrderByDescending(s => s.Place.y).First().Place;
                        int low = cluster[0].Place.y + cluster[0].Place.z - cluster[0].Path.Radius - railOut, high = cluster[^1].Place.y + cluster[^1].Place.z + cluster[^1].Path.Radius + railOut;
                        Add(Cut(PipeSheet.Rail, high - low), new Vector2Int(back.x - PipeSheet.Rail.width / 2, low), back, PipeRank.Support);
                    }

                    i = end;
                }
            }

            List<(Vector3Int Place, int Radius)> shelves = new(), hangers = new();
            foreach (Run run in _runs) {
                bool isHanging = run.Low.z > LowHeight;
                if (run.Axis == PipeAxis.Up && (IsOnWall(run) || IsWall(run.Low + Vector3Int.right * Size) || IsWall(run.Low + Vector3Int.left * Size))) {
                    foreach (Vector3Int place in GetPlaces(run, UprightStep, 0)) {
                        AddPart(run.Path, place, PipeSheet.GetPart(PipePart.Clamp, run.Axis), PipeRank.Clamp);
                    }
                } else if (run.Axis == PipeAxis.Across && !IsOnWall(run) && isHanging) {
                    foreach (Vector3Int place in GetPlaces(run, SupportStep, SupportStep / 2)) {
                        AddPart(run.Path, place, PipePart.Clamp, PipeRank.Clamp);
                        hangers.Add((place, run.Path.Radius));
                    }
                } else if (run.Axis == PipeAxis.Deep && isHanging) {
                    // Полка за трубой, кран или раструб ей не мешает
                    foreach (Vector3Int place in GetPlaces(run, HangerStep, HangerStep / 2, false)) {
                        shelves.Add((place, run.Path.Radius));
                    }
                }
            }

            AddShelves(shelves);
            // Соседние трубы поперёк комнаты висят на одной тяге
            foreach (var column in hangers.GroupBy(h => h.Place.x)) {
                List<(Vector3Int Place, int Radius)> line = column.OrderBy(h => h.Place.y).ToList();
                for (int i = 0; i < line.Count;) {
                    int end = i + 1;
                    while (end < line.Count && line[end].Place.y - line[end - 1].Place.y <= Size * 2) {
                        end++;
                    }

                    Vector3Int back = line[end - 1].Place;
                    AddRod(back, back.x - 1, line.GetRange(i, end - i).Min(h => h.Place.y + h.Place.z + h.Radius), back.y);
                    i = end;
                }
            }
        }

        // Трубы вглубь лежат на полке между двумя тягами, у соседних труб полка общая
        private void AddShelves(List<(Vector3Int Place, int Radius)> supports) {
            const int side = 5, maxGap = 30, maxStep = 40;
            foreach (var row in supports.GroupBy(s => s.Place.y)) {
                List<(Vector3Int Place, int Radius)> line = row.OrderBy(s => s.Place.x).ToList();
                for (int i = 0; i < line.Count;) {
                    int end = i + 1;
                    while (end < line.Count && line[end].Place.x - line[end - 1].Place.x <= maxGap && Mathf.Abs(line[end].Place.z - line[end - 1].Place.z) <= maxStep && !IsWallBetween(line[end - 1].Place, line[end].Place)) {
                        end++;
                    }

                    List<(Vector3Int Place, int Radius)> bundle = line.GetRange(i, end - i);
                    // Полка у дальнего края клетки: трубы лежат на ней, а не под ней
                    Vector3Int back = bundle[0].Place;
                    back.y = GetCell(back.y) * Size + Half;
                    int left = bundle.Min(s => s.Place.x - s.Radius) - side, right = bundle.Max(s => s.Place.x + s.Radius) + side, low = row.Key + bundle.Min(s => s.Place.z) - PipeSheet.Shelf.height;
                    AddRod(back, left + 1, low, row.Key);
                    AddRod(back, right - 3, low, row.Key);
                    Add(new RectInt(PipeSheet.Shelf.position, new Vector2Int(right - left, PipeSheet.Shelf.height)), new Vector2Int(left, low), back, PipeRank.Support);
                    Add(PipeSheet.ShelfEnd, new Vector2Int(left, low), back, PipeRank.Support);
                    Add(PipeSheet.ShelfEnd, new Vector2Int(right - 1, low), back, PipeRank.Support);
                    i = end;
                }
            }

            bool IsWallBetween(Vector3Int from, Vector3Int to) => IsWall(new Vector3Int((from.x + to.x) / 2, from.y, 0));
        }

        // От низа low до плиты над рядом y
        private void AddRod(Vector3Int place, int x, int low, int y) {
            const int plateShift = 3;
            int high = y + Ceiling;
            if (high <= low) {
                return;
            }

            Add(Cut(PipeSheet.Rod, high - low), new Vector2Int(x, low), place, PipeRank.Support);
            Add(PipeSheet.RodPlate, new Vector2Int(x - plateShift, high - PipeSheet.RodPlate.height), place, PipeRank.Support);
        }

        private static RectInt Cut(RectInt source, int height) => new(source.position, new Vector2Int(source.width, Mathf.Min(source.height, height)));

        private void AddHoles(Path path, PipeAxis axis, Vector3Int from, Vector3Int to) {
            if (axis == PipeAxis.Up) {
                return;
            }

            Run run = new(path, axis, from, to);
            Vector3Int step = axis == PipeAxis.Across ? Vector3Int.right : Vector3Int.up;
            for (int cell = GetCell(Get(run.Low, axis)); cell < GetCell(Get(run.High, axis) - 1); cell++) {
                Vector3Int border = run.Low;
                border[(int)axis] = cell * Size + Half;
                bool isWallAfter = IsWall(border + step), isWallBefore = IsWall(border - step);
                if (isWallAfter != isWallBefore) {
                    AddHole(path, axis, border, isWallAfter ? step : -step);
                }
            }
        }

        // direction — в какую сторону от точки стена
        private void AddHole(Path path, PipeAxis axis, Vector3Int point, Vector3Int direction) {
            Mark(path, point);
            if (axis == PipeAxis.Across) {
                AddPart(path, point, direction.x > 0 ? PipePart.SideHoleRight : PipePart.SideHoleLeft, PipeRank.Joint);
            } else if (axis == PipeAxis.Deep && direction.y > 0 && !_paths.Any(p => p != path && CoversHole(p, point))) {
                // С дальней стороны стены гильзы не видно
                AddPart(path, point, PipePart.WallHole, PipeRank.Hole);
            } else if (axis == PipeAxis.Deep && direction.y < 0 && point.z > LowHeight && _plan.GetRoom(new Vector2Int(GetCell(point.x), GetCell(point.y) - 2)) == null) {
                // За ближней наружной стеной ничего нет, и без фланца труба обрывалась бы в воздухе
                AddPart(path, point, PipePart.FrontHole, PipeRank.Joint);
            }
        }

        // Магистраль на стене прямо перед гильзой
        private static bool CoversHole(Path path, Vector3Int hole) {
            for (int i = 1; i < path.Points.Count; i++) {
                Vector3Int from = path.Points[i - 1], to = path.Points[i];
                bool isBefore = GetAxis(from, to) == PipeAxis.Across && hole.x > Mathf.Min(from.x, to.x) && hole.x < Mathf.Max(from.x, to.x) && hole.y - from.y is > 0 and < Half;
                if (isBefore && Mathf.Abs(hole.y + hole.z - from.y - from.z) <= path.Radius * 2) {
                    return true;
                }
            }

            return false;
        }

        private void AddShadow(Run run) {
            const int down = 4, right = 4, lowDown = 3;
            int radius = run.Path.Radius;
            Vector2Int low = ToScreen(run.Low), high = ToScreen(run.High);
            if (run.Axis != PipeAxis.Deep && FindWall((run.Low + run.High) / 2) is { } wall) {
                // Стена начинается от пола
                int foot = wall * Size - Half;
                RectInt area = run.Axis == PipeAxis.Across ? Between(new Vector2Int(low.x, low.y - radius - down), new Vector2Int(high.x, high.y)) : Between(new Vector2Int(low.x, low.y - 1), new Vector2Int(low.x + radius + right, high.y));
                area.yMin = Mathf.Max(area.yMin, foot);
                int cut = run.Axis == PipeAxis.Up ? Mathf.Clamp(run.Low.y + CutHeight, area.yMin, area.yMax) : area.yMin;
                if (cut > area.yMin) {
                    AddShadow(_shadows, run.Low, new RectInt(area.x, area.y, area.width, cut - area.yMin), false);
                }

                if (area.yMax > cut) {
                    AddShadow(_shadows, new Vector3Int(run.Low.x, run.Low.y, run.Axis == PipeAxis.Up ? CutHeight + 1 : run.Low.z), new RectInt(area.x, cut, area.width, area.yMax - cut), false);
                }
            } else if (run.Axis != PipeAxis.Up && !IsWall((run.Low + run.High) / 2)) {
                // Короткий отвод: пятнышко на полу читалось бы мусором
                if (run.Length < Size) {
                    return;
                }

                bool isLow = run.Low.z <= LowHeight;
                Vector2Int side = run.Axis == PipeAxis.Across ? new Vector2Int(0, radius) : new Vector2Int(radius, 0), shift = isLow ? new Vector2Int(run.Axis == PipeAxis.Deep ? right : 0, run.Low.z - lowDown) : Vector2Int.zero;
                AddShadow(isLow ? _shadows : _softShadows, run.Low, Between(new Vector2Int(run.Low.x, run.Low.y) - side + shift, new Vector2Int(run.High.x, run.High.y) + side + shift), true);
            }
        }

        private void AddShadow(Dictionary<PipeGroup, (int, List<RectInt>)> shadows, Vector3Int place, RectInt area, bool isOnFloor) {
            // Делится там же, где сетки
            const int part = GroupLength * Size;
            for (int x = area.xMin; x < area.xMax;) {
                int next = Mathf.Min(area.xMax, x - GetRemainder(x + Half, part) + part);
                Vector3Int at = new(x, place.y, place.z);
                PipeGroup group = GetGroup(at);
                if (isOnFloor) {
                    // На полу делить не по чему: одна сетка на весь этаж
                    group = new PipeGroup(0, 0, null, null, true);
                } else {
                    for (int cell = GetCell(x) + 1; cell * Size - Half < next; cell++) {
                        if (!GetGroup(new Vector3Int(cell * Size, at.y, at.z)).Equals(group)) {
                            next = cell * Size - Half;
                        }
                    }
                }

                if (!shadows.TryGetValue(group, out (int Depth, List<RectInt> Rects) found)) {
                    shadows[group] = found = (GetDepth(at), new List<RectInt>());
                }

                found.Rects.Add(new RectInt(x, area.y, next - x, area.height));
                x = next;
            }
        }

        // Тени соседних труб сливаются, а не темнеют на пересечении
        private void AddShadows(Dictionary<PipeGroup, (int Depth, List<RectInt> Rects)> shadows, RectInt source) {
            foreach ((PipeGroup group, (int depth, List<RectInt> rects)) in shadows) {
                int[] rows = rects.SelectMany(r => new[] { r.yMin, r.yMax }).Distinct().OrderBy(y => y).ToArray();
                for (int i = 1; i < rows.Length; i++) {
                    int end = int.MinValue, start = 0;
                    foreach (RectInt rect in rects.Where(r => r.yMin <= rows[i - 1] && r.yMax >= rows[i]).OrderBy(r => r.xMin)) {
                        if (rect.xMin > end) {
                            AddStrip(start, end, rows[i - 1], rows[i]);
                            (start, end) = (rect.xMin, rect.xMax);
                        } else {
                            end = Mathf.Max(end, rect.xMax);
                        }
                    }

                    AddStrip(start, end, rows[i - 1], rows[i]);
                }

                void AddStrip(int left, int right, int bottom, int top) {
                    for (int y = bottom; y < top; y += source.height) {
                        for (int x = left; x < right; x += source.width) {
                            _pieces.Add(new PipePiece {
                                Source = new RectInt(source.position, new Vector2Int(Mathf.Min(source.width, right - x), Mathf.Min(source.height, top - y))), Target = new Vector2Int(x, y), Depth = depth, Rank = PipeRank.Shadow, Group = group
                            });
                        }
                    }
                }
            }
        }

        private void AddPart(Path path, Vector3Int place, PipePart part, PipeRank rank) {
            if (IsInsideWall(place)) {
                return;
            }

            Add(PipeSheet.GetPart(path.Look, part), ToScreen(place) - Vector2Int.one * (PipeSheet.Cell / 2), place, rank);
            _parts.Add((_pieces[^1], path, place));
        }

        // Раструб шире трубы: если его закрывает такая же труба впереди, по бокам торчат только обрывки контура
        private void RemoveCovered() {
            const int near = 2, length = 10;
            HashSet<PipePiece> covered = new();
            foreach ((PipePiece piece, Path path, Vector3Int place) in _parts) {
                if (_runs.Any(r => r.Path == path && r.Axis == PipeAxis.Across && r.Low.y == place.y && r.Low.z == place.z && place.x >= r.Low.x && place.x <= r.High.x)) {
                    continue;
                }

                int screen = place.y + place.z;
                foreach (Run run in _runs) {
                    bool isBefore = run.Axis == PipeAxis.Up ? run.Low.y < place.y : run.Axis == PipeAxis.Deep && screen - run.Low.z < place.y;
                    if (isBefore && run.Path != path && Mathf.Abs(run.Low.x - place.x) <= near && run.Path.Radius >= path.Radius - 1 && screen - length >= run.Low.y + run.Low.z && screen + length <= run.High.y + run.High.z) {
                        covered.Add(piece);
                        break;
                    }
                }
            }

            _pieces.RemoveAll(covered.Contains);
        }

        private void Add(RectInt source, Vector2Int target, Vector3Int place, PipeRank rank) {
            _pieces.Add(new PipePiece { Source = source, Target = target, Depth = GetDepth(place), Rank = rank, Group = GetGroup(place) });
        }

        private void Mark(Path path, Vector3Int place) => _fittings[path].Add(place);

        // Поселенец у самой стены стоит перед трубой второго ряда
        private int GetDepth(Vector3Int place) {
            const int nearest = 29;
            return FindWall(place) is { } wall ? Mathf.Max(place.y, wall * Size - nearest) : place.y;
        }

        // Ряд стены, к которой прижата труба
        private int? FindWall(Vector3Int place) {
            Vector2Int cell = new(GetCell(place.x), GetCell(place.y - 1));
            return place.y >= cell.y * Size && IsWall(cell + Vector2Int.up) && !IsWall(cell) ? cell.y + 1 : null;
        }

        // Начало трубы бывает внутри боковой стены, поэтому смотрим на середину
        private bool IsOnWall(Run run) => FindWall((run.Low + run.High) / 2) != null;

        private PipeGroup GetGroup(Vector3Int place) {
            // Труба на высоте закрывает комнату за ближайшей стеной и должна гаснуть вместе с этой стеной
            Vector2Int cell = new(GetCell(place.x), GetCell(place.y - 1));
            if (!_groups.TryGetValue(cell, out PipeGroup group)) {
                int? wall = null;
                for (int y = cell.y + 1; y < cell.y + Storeys.Height && wall == null; y++) {
                    wall = IsWall(new Vector2Int(cell.x, y)) ? y : null;
                }

                RoomPlan behind = wall is { } row ? Enumerable.Range(1, Storeys.Height).Select(i => _plan.GetRoom(new Vector2Int(cell.x, row + i))).FirstOrDefault(r => r != null) : null;
                _groups[cell] = group = new PipeGroup(Mathf.FloorToInt(cell.x / (float)GroupLength), 0, behind == null ? null : wall, behind);
            }

            return place.z <= CutHeight ? new PipeGroup(group.From, GetDepth(place), null, null) : new PipeGroup(group.From, GetDepth(place), group.Wall, group.Behind);
        }

        private bool IsWall(Vector3Int place) => IsWall(new Vector2Int(GetCell(place.x), GetCell(place.y)));

        // Гильзы стоят ровно на грани стены, их это не касается
        private bool IsInsideWall(Vector3Int place) {
            if (!IsWall(place) || GetRemainder(place.x + Half, Size) == 0 || GetRemainder(place.y + Half, Size) == 0) {
                return false;
            }

            // Ближняя стена комнаты срезана или ниже трубы: без колена труба обрывалась бы над ней в воздухе
            Vector2Int cell = new(GetCell(place.x), GetCell(place.y));
            return _plan.GetRoom(cell + Vector2Int.down) != null || _plan.GetRoom(cell + Vector2Int.up) == null;
        }

        private bool IsWall(Vector2Int cell) => _walls.Contains(cell);

        private static int GetCell(int pixel) => Mathf.FloorToInt((pixel + Half) / (float)Size);
        private static Vector2Int ToScreen(Vector3Int point) => new(point.x, point.y + point.z);
        private static RectInt Between(Vector2Int low, Vector2Int high) => new(low, high - low);
        private static int Get(Vector3Int point, PipeAxis axis) => point[(int)axis];
        private static int GetLength(Vector3Int from, Vector3Int to) => Mathf.Abs(from.x - to.x) + Mathf.Abs(from.y - to.y) + Mathf.Abs(from.z - to.z);
        private static int GetRemainder(int value, int count) => (value % count + count) % count;
        private static PipeAxis GetAxis(Vector3Int from, Vector3Int to) => from.x != to.x ? PipeAxis.Across : from.y != to.y ? PipeAxis.Deep : PipeAxis.Up;
        private static Vector3Int GetStep(Vector3Int from, Vector3Int to) => new(System.Math.Sign(to.x - from.x), System.Math.Sign(to.y - from.y), System.Math.Sign(to.z - from.z));
    }
}
