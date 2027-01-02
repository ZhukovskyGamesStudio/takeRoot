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

        // На столько середина гильзы в ближней стене выше края пола
        private const int NearHole = 6;

        // Насколько кольцо выше тройника на лице стены
        private const int SleeveHeight = 13;

        private class Path {
            public PipeLook Look;
            public List<Vector3Int> Points;
            public PipeEnd Start, End;
            public bool IsMerged;

            // Сток, который вынесли из стены на её лицо
            public bool IsOnFace;

            // Кусок магистрали на лице стены: сверху он уходит в неё через кольцо, снизу продолжается сама магистраль
            public bool IsAtSleeve;

            // Конец спрятан в стене: там труба не кончается, а выходит из неё в другом месте
            public bool IsStartHidden, IsEndHidden;

            // Труба, в которую врезан конец
            public Host StartHost, EndHost;

            // Чей это конец в данных
            public BasementPipe StartPipe, EndPipe;

            // Какая это труба: у куска между двумя стенами своих концов нет
            public BasementPipe Pipe;
            public int Radius => PipeSheet.GetRadius(Look);
        }

        private class Host {
            public Path Path;
            public PipeAxis Axis;
            public Vector3Int Point;

            // Отвод дотянули до поворота стояка: сам стояк может отойти в сторону
            public bool IsReached;
        }

        // Труба, начало которой ушло в потолок
        private class Riser {
            public Path Path;
            public Vector3Int Top => Path.Points[0];

            // Пришла от дальней стены и поднимается перед собой же
            public bool IsLoop => Path.Points.Count > 2 && GetAxis(Path.Points[1], Path.Points[2]) == PipeAxis.Deep && Path.Points[2].y > Path.Points[1].y;

            // В какую сторону уходит и на какой высоте экрана
            public int Turn => Path.Points.Select(p => System.Math.Sign(p.x - Top.x)).FirstOrDefault(s => s != 0);
            public int Leave => GetScreen(Path.Points.TakeWhile(p => p.x == Top.x).Last());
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
        private readonly List<List<(Vector3Int Top, int Radius)>> _plates = new();
        private readonly List<RectInt> _taps = new();
        private readonly List<(PipePiece Piece, Path Path, Vector3Int Place)> _parts = new();

        // Где кабель входит сверху в шкаф: там он лежит перед ним, а не за ним
        private readonly List<Vector3Int> _cabinets = new();

        // Лежачая труба соединена с отвесной за ней перемычкой, которой на экране не видно
        private readonly List<(Host Level, Host Under)> _crossings = new();

        // Только для линзы: убранные с рисунка трубы и части одной трубы по разные стороны стены
        private readonly List<Path> _removed = new();
        private readonly List<(Path Path, Path Other)> _splits = new();

        // Спуски от тройников на лице стены к магистрали, которая в эту стену вошла ниже
        private readonly List<Path> _drops = new();

        // Где уже стоит колено, тройник или кран: креплению и раструбу там не место
        private readonly Dictionary<Path, List<Vector3Int>> _fittings = new();
        private readonly Dictionary<PipeGroup, (int Depth, List<RectInt> Rects)> _shadows = new();
        private readonly Dictionary<Vector2Int, PipeGroup> _groups = new();

        // Отводы стояков под потолком: каждый гаснет целиком, даже если стоит перед двумя стенами сразу
        private readonly List<(Vector3Int Low, Vector3Int High, PipeGroup Group)> _bends = new();

        private PipeTiler(HousePlan plan, bool isCutWithWall) {
            _plan = plan;
            _isCutWithWall = isCutWithWall;
            _walls = plan.Walls.Concat(plan.Passages.Where(p => p.IsInHorizontalWall).SelectMany(p => p.Area.GetCells())).ToHashSet();
            _lowItems = plan.WallItems.Where(i => WallItemShapes.Get(i.Type).Bottom < 1f).SelectMany(i => Enumerable.Range(0, WallItemShapes.Get(i.Type).Width).Select(x => i.Position + Vector2Int.right * x)).ToHashSet();
        }

        // isCutWithWall — у срезанной стены стояк срезан вместе с ней, а не просвечивает
        public static List<PipePiece> Lay(HousePlan plan, IEnumerable<(BasementPipe Pipe, PipeLook Look)> pipes, bool isCutWithWall = false) {
            PipeTiler tiler = new(plan, isCutWithWall);
            List<BasementPipe> hidden = tiler.Arrange(pipes);
            if (!isCutWithWall) {
                tiler.FindBends();
            }

            foreach (Path path in tiler._paths) {
                tiler.LayPath(path);
            }

            tiler.AddCrossings();
            if (plan.IsBasement && !isCutWithWall) {
                // Линза ведёт трубы там, где они нарисованы
                tiler.Remember(hidden);
            }

            tiler.AddSupports();
            if (!isCutWithWall) {
                tiler.RemoveCovered();
            }

            tiler.AddPlates();
            tiler.AddShadows();
            return tiler._pieces.OrderByDescending(p => p.Depth).ThenBy(p => p.Rank).ToList();
        }

        private void Remember(List<BasementPipe> hidden) {
            hidden.AddRange(_removed.Where(p => p.StartHost == null || p.EndHost == null).Select(p => p.Pipe));
            var links = _crossings.Where(c => _paths.Contains(c.Level.Path) && _paths.Contains(c.Under.Path)).Select(c => (Path: c.Level.Path, From: c.Level.Point, To: c.Under.Point))
                .Concat(_removed.Where(p => p.StartHost != null && p.EndHost != null).Select(p => (Path: p, From: p.StartHost.Point, To: p.EndHost.Point)))
                .Concat(_splits.Select(s => (s.Path, From: s.Path.Points[s.Path.EndPipe == null ? ^1 : 0], To: s.Other.Points[s.Other.StartPipe == null ? 0 : ^1])));
            DrawnPipes.Remember(_plan, _pieces, _paths.Select(p => new DrawnPipes.Line { Pipe = p.Pipe, Points = p.Points, Start = p.Start, End = p.End, StartPipe = p.StartPipe, EndPipe = p.EndPipe, StartHost = p.StartHost?.Path.Points, EndHost = p.EndHost?.Path.Points }), links.Select(l => (l.Path.Pipe, l.From, l.To)), hidden);
        }

        // Отвесные на экране куски труб и краны там, где их нарисует Lay: стояки одного места он сам разводит в стороны
        public static List<PipeColumn> GetColumns(HousePlan plan, IEnumerable<(BasementPipe Pipe, PipeLook Look)> pipes) {
            // Корпус крана, рисунок вокруг него пустой
            const int tapHalf = 5;
            PipeTiler tiler = new(plan, false);
            tiler.Arrange(pipes);
            List<PipeColumn> columns = new();
            foreach (Path path in tiler._paths) {
                for (int i = 1; i < path.Points.Count; i++) {
                    Vector2Int from = ToScreen(path.Points[i - 1]), to = ToScreen(path.Points[i]);
                    if (from.x == to.x && from.y != to.y) {
                        columns.Add(new PipeColumn { Look = path.Look, Area = Between(Vector2Int.Min(from, to) + Vector2Int.left * path.Radius, Vector2Int.Max(from, to) + Vector2Int.right * path.Radius) });
                    }
                }

                tiler._pieces.Clear();
                tiler.AddTaps(path);
                foreach (PipePiece tap in tiler._pieces.Where(p => p.Source.position == PipeSheet.UprightTap.position)) {
                    columns.Add(new PipeColumn { Look = path.Look, IsTap = true, Area = new RectInt(tap.Target.x + tap.Source.width / 2 - tapHalf, tap.Target.y, tapHalf * 2, tap.Source.height) });
                }
            }

            return columns;
        }

        // Где пройдёт каждая труба, до самого рисования. Возвращает те, которые не рисуются вовсе
        private List<BasementPipe> Arrange(IEnumerable<(BasementPipe Pipe, PipeLook Look)> pipes) {
            List<BasementPipe> hidden = new();
            foreach ((BasementPipe pipe, PipeLook look) in pipes) {
                int count = _paths.Count;
                AddPath(pipe, look);
                if (_paths.Count == count) {
                    hidden.Add(pipe);
                }
            }

            CutShared();
            Merge();
            _paths.ForEach(DropAtTurn);
            _paths.ForEach(LevelRiser);
            // Стояк дальше ищут по началу трубы
            _paths.Where(p => p.Start != PipeEnd.Ceiling && p.End == PipeEnd.Ceiling).ToList().ForEach(Reverse);
            NudgeFromWalls();
            FindHosts();
            ArrangeRisers();
            foreach (Path path in _paths) {
                _fittings[path] = new List<Vector3Int>();
            }

            return hidden;
        }

        private void AddPath(BasementPipe pipe, PipeLook look) {
            // Что ниже пола, показывает только линза
            if (pipe.Way.All(p => p.z < 0f)) {
                return;
            }

            // Вся внутри стен. Квартирные стояки в стене остаются: к ним подходят отводы
            float? face = null;
            if (!_isCutWithWall && pipe.Way.All(p => IsWall(Vector3Int.RoundToInt(new Vector3(p.x, p.y) * Size)))) {
                face = GetDrainFace(_plan, pipe);
                if (face == null) {
                    return;
                }
            }

            List<Vector3Int> points = new();
            foreach (Vector3 point in pipe.Way) {
                Vector3Int next = Vector3Int.RoundToInt(new Vector3(point.x, face ?? point.y, Mathf.Clamp(point.z, 0f, Storeys.Height)) * Size);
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
            } else {
                SlideJogs(points);
            }

            LeaveFarWall(points);

            // Из ближней стены вышла и в неё же вернулась: в комнате от неё остался бы обрывок
            const int shortLoop = 64;
            if (points.Count > 1 && IsInNearWall(points[0]) && IsInNearWall(points[^1]) && points.All(p => Mathf.Abs(p.x - points[0].x) + Mathf.Abs(p.y - points[0].y) <= shortLoop)) {
                return;
            }

            // Ступенька уклона у самого конца лежака: конец сразу на её высоте
            const int slope = 2;
            if (points.Count > 2 && pipe.Start == PipeEnd.Joint && GetAxis(points[0], points[1]) == PipeAxis.Up && GetLength(points[0], points[1]) <= slope) {
                points.RemoveAt(0);
            }

            if (points.Count > 2 && pipe.End == PipeEnd.Joint && GetAxis(points[^1], points[^2]) == PipeAxis.Up && GetLength(points[^1], points[^2]) <= slope) {
                points.RemoveAt(points.Count - 1);
            }

            StraightenSteps(points, pipe.Start, PipeSheet.GetBend(look) * 2);
            points.Reverse();
            StraightenSteps(points, pipe.End, PipeSheet.GetBend(look) * 2);
            points.Reverse();
            if (points.Count < 2) {
                return;
            }

            PipeEnd start = LeaveNearWall(points, pipe.Start);
            StraightenRiser(points, start);
            start = LeaveNearWall(points, start);
            StraightenEntry(points, start);
            HideFarDrop(points, start);
            points.Reverse();
            PipeEnd end = LeaveNearWall(points, pipe.End);
            StraightenRiser(points, end);
            end = LeaveNearWall(points, end);
            StraightenEntry(points, end);
            HideFarDrop(points, end);
            points.Reverse();
            if (points.Count > 1) {
                points[0] = start == PipeEnd.Wall ? LeaveWall(points[0], points[1]) : points[0];
                points[^1] = end == PipeEnd.Wall ? LeaveWall(points[^1], points[^2]) : points[^1];
                if (PipeSheet.IsCable(look)) {
                    EnterCabinet(points, start, 0);
                    EnterCabinet(points, end, points.Count - 1);
                }

                ReachNearWall(points, start);
                points.Reverse();
                ReachNearWall(points, end);
                points.Reverse();

                Path path = new() { Look = look, Points = points, Start = start, End = end, StartPipe = pipe, EndPipe = pipe, Pipe = pipe, IsOnFace = face != null };
                while (path != null) {
                    _paths.Add(path);
                    Path rest = SplitInWall(path);
                    if (rest != null) {
                        _splits.Add((path, rest));
                    }

                    path = rest;
                }
            }
        }

        // Толстый сток в стену не прячут: отвод, который весь прошёл бы вдоль неё, идёт по её лицу. Возвращает глубину лица в клетках
        public static float? GetDrainFace(HousePlan plan, BasementPipe pipe) {
            Vector3 first = pipe.Way[0];
            bool isAlong = pipe is { Kind: NetworkKind.Sewer, Start: PipeEnd.Ceiling, End: PipeEnd.Joint } && pipe.Way.All(p => p.y == first.y) && pipe.Way.Any(p => p.x != first.x);
            int row = Mathf.RoundToInt(first.y);
            return isAlong && pipe.Way.All(p => plan.GetRoom(new Vector2Int(Mathf.RoundToInt(p.x), row - 1)) != null) ? row - (Half + 1f) / Size : null;
        }

        // Труба прошла вдоль внутри боковой стены и вышла из неё от зрителя. На экране это два разных места,
        // поэтому дальше она отдельная и начинается у среза стены, как все. Возвращает эту вторую часть
        private Path SplitInWall(Path path) {
            List<Vector3Int> points = path.Points;
            for (int i = 1; i < points.Count - 2; i++) {
                bool isAcross = GetAxis(points[i], points[i + 1]) == PipeAxis.Across && IsWall(points[i]) && IsWall(points[i + 1]) && points[i].z > LowHeight;
                if (!isAcross || GetAxis(points[i - 1], points[i]) != PipeAxis.Deep || GetAxis(points[i + 1], points[i + 2]) != PipeAxis.Deep || points[i - 1].y > points[i].y == points[i + 2].y > points[i].y) {
                    continue;
                }

                // Шагнула вбок внутри поперечной стены: с двух её сторон это два разных места
                List<Vector3Int> enter = points.Take(i + 1).ToList(), leave = points.Skip(i + 1).ToList();
                enter[^1] = LeaveWall(enter[^1], enter[^2]);
                leave[0] = LeaveWall(leave[0], leave[1]);
                ReachNearWall(leave, PipeEnd.Wall);
                enter.Reverse();
                ReachNearWall(enter, PipeEnd.Wall);
                enter.Reverse();
                Path other = new() { Look = path.Look, Points = leave, Start = PipeEnd.Wall, End = path.End, IsEndHidden = path.IsEndHidden, EndPipe = path.EndPipe, Pipe = path.Pipe };
                (path.Points, path.End, path.IsEndHidden, path.EndPipe) = (enter, PipeEnd.Wall, false, null);
                return other;
            }

            for (int i = 1; i < points.Count; i++) {
                if (GetAxis(points[i - 1], points[i]) != PipeAxis.Deep || points[i].z <= LowHeight) {
                    continue;
                }

                bool isAway = points[i].y > points[i - 1].y;
                int low = Mathf.Min(points[i - 1].y, points[i].y), high = Mathf.Max(points[i - 1].y, points[i].y);
                for (int row = GetCell(low); row * Size + Half < high; row++) {
                    Vector3Int inside = new(points[i].x, row * Size, points[i].z);
                    if (!IsWall(inside) || !IsWall(inside + Vector3Int.down * Size) || IsWall(inside + Vector3Int.up * Size)) {
                        continue;
                    }

                    Vector3Int exit = inside + Vector3Int.up * Half;
                    List<Vector3Int> before = points.Take(i).ToList(), after = points.Skip(i).ToList();
                    Path rest = new() { Look = path.Look, End = path.End, IsEndHidden = path.IsEndHidden, EndPipe = path.EndPipe, Pipe = path.Pipe };
                    if (isAway) {
                        before.Add(inside);
                        after.Insert(0, exit);
                        ReachNearWall(after, PipeEnd.Wall);
                        rest.Start = path.End = PipeEnd.Wall;
                        path.IsEndHidden = true;
                    } else {
                        before.Add(exit);
                        before.Reverse();
                        ReachNearWall(before, PipeEnd.Wall);
                        before.Reverse();
                        after.Insert(0, inside);
                        rest.Start = path.End = PipeEnd.Wall;
                        rest.IsStartHidden = true;
                        path.IsEndHidden = false;
                    }

                    path.Points = before;
                    path.EndPipe = null;
                    rest.Points = after;
                    return rest;
                }
            }

            return null;
        }

        // Щель для кабелей чуть ниже верха шкафа
        private void EnterCabinet(List<Vector3Int> points, PipeEnd end, int i) {
            const int slot = 8;
            if (end == PipeEnd.Device) {
                points[i] += Vector3Int.back * slot;
                _cabinets.Add(points[i]);
            }
        }

        // Ввод сквозь стену делает шаг вбок короче колена: на экране он лёг бы на соседнюю трубу, поэтому сразу входит на своём месте
        private static void StraightenEntry(List<Vector3Int> points, PipeEnd end) {
            const int longest = 18;
            int turn = points.FindIndex(p => p.x != points[0].x);
            if (end != PipeEnd.Wall || turn < 2 || turn == points.Count - 1 || Mathf.Abs(points[turn].x - points[0].x) > longest || GetAxis(points[turn], points[turn + 1]) == PipeAxis.Across) {
                return;
            }

            int side = points[turn].x - points[0].x;
            for (int i = 0; i < turn; i++) {
                points[i] += Vector3Int.right * side;
            }

            points.RemoveAt(turn);
            if (GetAxis(points[turn - 2], points[turn - 1]) == GetAxis(points[turn - 1], points[turn])) {
                points.RemoveAt(turn - 1);
            }
        }

        // Крайний стояк пучка вплотную к боковой стене: чашка и хомут легли бы на её срез, поэтому весь пучок чуть отходит
        private void NudgeFromWalls() {
            const int flange = 9, farthest = 13, chain = 14;
            foreach (int side in new[] { 1, -1 }) {
                List<Path> loops = _paths.Where(p => p.Start == PipeEnd.Ceiling && p.Points.Count > 2 && !PipeSheet.IsCable(p.Look)).OrderBy(p => p.Points[0].x * side).ToList();
                foreach (Path first in loops) {
                    int edge = first.Points[0].x - side * (first.Radius + flange), cell = GetCell(edge);
                    if (!first.Points.Any(p => p.x == first.Points[0].x && IsSideWall(new Vector3Int(cell * Size, p.y, 0)))) {
                        continue;
                    }

                    int shift = cell * Size + side * Half - edge, x = first.Points[0].x;
                    if (shift * side <= 0 || shift * side > farthest) {
                        continue;
                    }

                    foreach (Path path in loops.Where(p => p.Points[0].x * side >= x * side && Mathf.Abs(p.Points[0].y - first.Points[0].y) <= Size * 2).ToList()) {
                        int from = path.Points[0].x;
                        if (Mathf.Abs(from - x) > chain) {
                            break;
                        }

                        x = from;
                        if (path.Points.All(p => p.x == from) && path.End == PipeEnd.Joint) {
                            StretchTo(path, path.Points[^1], shift);
                        }

                        for (int i = 0; i < path.Points.Count && path.Points[i].x == from; i++) {
                            path.Points[i] += Vector3Int.right * shift;
                        }
                    }
                }
            }
        }

        // Стояк сдвинулся вместе с врезкой: магистраль, которая у неё кончалась, тянется следом
        private void StretchTo(Path riser, Vector3Int joint, int shift) {
            foreach (List<Vector3Int> points in _paths.Where(p => p != riser).Select(p => p.Points)) {
                if (points[0] == joint && GetAxis(points[0], points[1]) == PipeAxis.Across) {
                    points[0] += Vector3Int.right * shift;
                } else if (points[^1] == joint && GetAxis(points[^1], points[^2]) == PipeAxis.Across) {
                    points[^1] += Vector3Int.right * shift;
                }
            }
        }

        private bool IsSideWall(Vector3Int place) => IsWall(place) && !IsWall(place + Vector3Int.right * Size) && !IsWall(place + Vector3Int.left * Size);

        // За местом под потолком на экране видно срез боковой стены
        private bool IsOverSideWall(Vector3Int place) => IsSideWall(new Vector3Int(place.x, GetScreen(place), 0));

        // Ближняя стена срезана почти до пола. Труба под потолком, которая в неё уходит, кончалась бы на экране посреди комнаты,
        // поэтому спускается по стене до среза
        private void ReachNearWall(List<Vector3Int> points, PipeEnd end) {
            const int near = 12;
            Vector3Int point = points[0];
            if (end == PipeEnd.Wall && GetAxis(point, points[1]) == PipeAxis.Across && !IsWall(point) && IsWall(point + Vector3Int.down * near) && point.z > LowHeight) {
                // Идёт вдоль ближней стены и уходит в неё
                points.Insert(0, new Vector3Int(point.x, point.y, 0));
                return;
            }

            if (end == PipeEnd.Wall && GetAxis(point, points[1]) == PipeAxis.Deep && points[1].y > point.y && point.z > LowHeight && !IsPassage(point + Vector3Int.down)) {
                points.Insert(0, new Vector3Int(point.x, point.y, NearHole));
            }
        }

        private bool IsPassage(Vector3Int place) => !_plan.Walls.Contains(new Vector2Int(GetCell(place.x), GetCell(place.y)));

        // Стена между комнатой и зрителем
        private bool IsInNearWall(Vector3Int point) => IsWall(point + Vector3Int.down) && _plan.GetRoom(new Vector2Int(GetCell(point.x), GetCell(point.y - 1) - 1)) == null && _plan.GetRoom(new Vector2Int(GetCell(point.x), GetCell(point.y - 1) + 1)) != null;

        // Стояк внутри ближней стены не виден, сколько бы поворотов он там ни сделал: труба просто выходит из стены
        private PipeEnd LeaveNearWall(List<Vector3Int> points, PipeEnd end) {
            // Точка на самой грани ещё в стене
            bool IsInside(Vector3Int point) => IsWall(point + Vector3Int.down);
            int leave = points.FindIndex(p => !IsInside(p));
            if (end == PipeEnd.Wall && leave > 1 && GetAxis(points[leave - 1], points[leave]) == PipeAxis.Across) {
                // Прошла внутри стены и вышла вбок: видно её только от этой грани
                points.RemoveRange(0, leave - 1);
                return end;
            }

            bool isFromWall = end == PipeEnd.Wall && leave > 1;
            if (!isFromWall && (end != PipeEnd.Ceiling || leave < 1 || GetAxis(points[0], points[1]) != PipeAxis.Up) || GetAxis(points[leave - 1], points[leave]) != PipeAxis.Deep || points[leave].y < points[leave - 1].y) {
                return end;
            }

            Vector3Int exit = points[leave - 1];
            while (IsInside(exit + Vector3Int.up * Size)) {
                exit += Vector3Int.up * Size;
            }

            if (exit.y >= points[leave].y || !_plan.IsFloor(new Vector2Int(GetCell(exit.x), GetCell(exit.y - 1) + 1))) {
                return end;
            }

            points.RemoveRange(0, leave - 1);
            points[0] = exit;
            return PipeEnd.Wall;
        }

        // Стояк под самым потолком делает шаг вглубь или вбок короче своего колена. Проще сразу поставить его на место
        private void StraightenRiser(List<Vector3Int> points, PipeEnd end) {
            const int longestDeep = 32, longestSide = 18;
            int leave = points.FindIndex(p => p.y != points[0].y);
            bool isInside = end == PipeEnd.Ceiling && leave > 2 && IsInNearWall(points[0]) && Mathf.Abs(points[leave].y - points[0].y) <= longestDeep;
            if (isInside) {
                // Разводка внутри ближней стены: выносим её на грань, туда же, куда выходит труба
                for (int i = 0; i < leave; i++) {
                    points[i] = new Vector3Int(points[i].x, points[leave].y, points[i].z);
                }

                points.RemoveAt(leave);
            }

            while (end == PipeEnd.Ceiling && points.Count > 2 && GetAxis(points[0], points[1]) == PipeAxis.Up) {
                PipeAxis axis = GetAxis(points[1], points[2]);
                int length = GetLength(points[1], points[2]);
                if (axis == PipeAxis.Deep ? length > longestDeep : length > longestSide || points.Count == 3 && !isInside) {
                    return;
                }

                points[0] += points[2] - points[1];
                points.RemoveAt(1);
                if (points.Count > 2 && GetAxis(points[1], points[2]) == PipeAxis.Up && points[2].z < points[1].z) {
                    points.RemoveAt(1);
                }
            }
        }

        // Короткий шаг вглубь ломает колено или торчит над ним обрубком. Остаток трубы переносится в ту же глубину, на экране он там же
        private static void StraightenJogs(List<Vector3Int> points) {
            const int longest = 32;
            for (int i = 1; i < points.Count - 2; i++) {
                int jog = points[i + 1].y - points[i].y;
                if (GetAxis(points[i], points[i + 1]) != PipeAxis.Deep || Mathf.Abs(jog) > longest) {
                    continue;
                }

                bool isAfterUp = GetAxis(points[i - 1], points[i]) == PipeAxis.Up;
                if (!isAfterUp && GetAxis(points[i + 1], points[i + 2]) != PipeAxis.Up) {
                    continue;
                }

                // Ступенька достаётся соседнему отвесному куску
                points.RemoveAt(isAfterUp ? i : i + 1);
                for (int j = isAfterUp ? i : i + 1; j < points.Count; j++) {
                    points[j] += new Vector3Int(0, -jog, jog);
                }
            }
        }

        // Первый же шаг вбок короче двух колен рисуется узлом из обрубков. Начало трубы сразу встаёт туда, куда она шагнёт
        private void StraightenSteps(List<Vector3Int> points, PipeEnd end, int longest) {
            int turn = points.FindIndex(p => p.x != points[0].x);
            if (end != PipeEnd.Ceiling || turn < 2 || Mathf.Abs(points[turn].x - points[0].x) >= longest || turn + 1 < points.Count && points[turn + 1].x != points[turn].x || IsWall(new Vector3Int(points[turn].x, points[0].y, 0)) != IsWall(points[0])) {
                return;
            }

            for (int i = 0; i < turn; i++) {
                points[i] = new Vector3Int(points[turn].x, points[i].y, points[i].z);
            }

            points.RemoveAt(turn);
            if (turn < points.Count && GetAxis(points[turn - 2], points[turn - 1]) == GetAxis(points[turn - 1], points[turn]) && Vector3.Dot(points[turn - 1] - points[turn - 2], points[turn] - points[turn - 1]) > 0f) {
                points.RemoveAt(turn - 1);
            }
        }

        // Конец врезан и сдвинуться не может. Шаг вглубь перед отвесным куском достаётся куску за ним
        private static void SlideJogs(List<Vector3Int> points) {
            const int longest = 32;
            for (int i = 1; i < points.Count - 3; i++) {
                if (GetAxis(points[i], points[i + 1]) != PipeAxis.Deep || GetLength(points[i], points[i + 1]) > longest || GetAxis(points[i + 1], points[i + 2]) != PipeAxis.Up || GetAxis(points[i + 2], points[i + 3]) != PipeAxis.Deep) {
                    continue;
                }

                points[i + 2] = new Vector3Int(points[i].x, points[i].y, points[i + 2].z);
                points.RemoveAt(i + 1);
                if (points[i + 1] == points[i + 2]) {
                    points.RemoveAt(i + 1);
                }
            }
        }

        // Труба зашла в дальнюю стену, прошла в ней вбок и вернулась: на экране осталось бы два обрубка, поэтому она идёт по самой стене
        private void LeaveFarWall(List<Vector3Int> points) {
            for (int i = 1; i < points.Count - 2; i++) {
                if (GetAxis(points[i], points[i + 1]) != PipeAxis.Across || !IsWall(points[i]) || !IsWall(points[i + 1]) || points[i - 1].y > points[i].y || points[i + 2].y > points[i].y || points[i - 1].x != points[i].x || points[i + 2].x != points[i + 1].x) {
                    continue;
                }

                int face = GetCell(points[i].y) * Size - Half - 1;
                if (points[i - 1].y > face + 1 && points[i + 2].y > face + 1) {
                    continue;
                }

                for (int j = 0; j < points.Count; j++) {
                    points[j] = new Vector3Int(points[j].x, j == i || j == i + 1 || points[j].y == face + 1 ? face : points[j].y, points[j].z);
                }

                for (int j = points.Count - 1; j > 0; j--) {
                    if (points[j] == points[j - 1]) {
                        points.RemoveAt(j);
                    }
                }

                return;
            }
        }

        // Внутри стены трубы не видно, она кончается у гильзы
        private Vector3Int LeaveWall(Vector3Int point, Vector3Int next) {
            int axis = (int)GetAxis(point, next);
            if (axis == (int)PipeAxis.Up) {
                return point;
            }

            // Снаружи грунт и срез стены: труба начинается от внутренней грани
            int side = next[axis] > point[axis] ? 1 : -1;
            Vector3Int step = Vector3Int.zero, inner = point;
            step[axis] = side * Size;
            while (!IsRoom(inner) && (next[axis] - inner[axis]) * side > Size) {
                inner += step;
            }

            if (IsRoom(inner) && IsWall(inner - step)) {
                point = inner - step;
            }

            if (!IsWall(point)) {
                return point;
            }

            point[axis] = GetCell(point[axis]) * Size + side * Half;
            if (axis == (int)PipeAxis.Deep && next.y > point.y && point.z <= LowHeight) {
                // Ближняя стена срезана: на экране труба у пола доходит до её края
                point.y -= point.z - NearHole;
            }

            return point;
        }

        private bool IsRoom(Vector3Int place) => !IsWall(place) && _plan.IsFloor(new Vector2Int(GetCell(place.x), GetCell(place.y)));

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
                    ends[0].EndPipe = ends[1].EndPipe;
                    ends[0].IsEndHidden = ends[1].IsEndHidden;
                    ends[1].IsMerged = true;
                    isChanged = true;
                }

                _paths.RemoveAll(p => p.IsMerged);
            }
        }

        private static void Reverse(Path path) {
            path.Points.Reverse();
            (path.Start, path.End) = (path.End, path.Start);
            (path.StartPipe, path.EndPipe) = (path.EndPipe, path.StartPipe);
            (path.StartHost, path.EndHost) = (path.EndHost, path.StartHost);
            (path.IsStartHidden, path.IsEndHidden) = (path.IsEndHidden, path.IsStartHidden);
        }

        private void FindHosts() {
            foreach (Path path in _paths) {
                path.StartHost = path.Start == PipeEnd.Joint ? FindHost(path.Points[0], path) : null;
                path.EndHost = path.End == PipeEnd.Joint ? FindHost(path.Points[^1], path) : null;
            }

            foreach (Path path in _paths.Where(p => p.Points.Count > 1)) {
                ReachMoved(path);
                Reverse(path);
                ReachMoved(path);
                Reverse(path);
            }

            foreach (Path path in _paths) {
                StraightenSides(path);
                Reverse(path);
                StraightenSides(path);
                Reverse(path);
            }

            // Перемычка лежит на экране поверх трубы, в которую врезана
            foreach (Path path in _paths.Where(p => p.StartHost != null && p.EndHost != null && p.Points.All(v => v.x == p.Points[0].x) && (IsOver(p, p.StartHost) || IsOver(p, p.EndHost))).ToList()) {
                Host under = path.StartHost.Axis == PipeAxis.Across ? path.EndHost : path.StartHost;
                // Гребёнка на одной высоте со стояком: на обоих концах перемычки нашёлся он, как более толстый
                Host level = new[] { path.StartHost, path.EndHost, FindHost(path.Points[0], path, under.Path), FindHost(path.Points[^1], path, under.Path) }.FirstOrDefault(h => h?.Axis == PipeAxis.Across && h.Path != under.Path);
                if (level != null && under.Axis != PipeAxis.Across) {
                    _crossings.Add((level, under));
                }

                Remove(path);
            }

            foreach (Path path in _paths) {
                OpenDrop(path);
                Reverse(path);
                OpenDrop(path);
                Reverse(path);
            }

            if (_isCutWithWall) {
                // Стояк срезает вместе со стеной, и отвод, укороченный до него на экране, повис бы в воздухе
                return;
            }

            _paths.ForEach(TrimEnds);
            foreach (Path path in _paths.Where(p => p.IsOnFace && p.EndHost is { Axis: PipeAxis.Deep })) {
                RaiseSleeve(path);
            }

            _paths.AddRange(_drops);
        }

        // Отвод подошёл к стене выше магистрали, и тройник повис бы над её кольцом на голой стене.
        // Магистраль поднимается по стене до него. Под самым потолком кольцу над тройником места нет
        private void AddSleeve(Path path, Path main, Vector3Int joint, Vector3Int inside) {
            const int ring = 12;
            bool isRaised = IsWall(inside) && !IsWall(joint) && FindWall(joint) != null && joint.z > inside.z && GetColumnAxis(main, inside) == PipeAxis.Deep;
            if (!isRaised || PipeSheet.IsCable(path.Look) || joint.z + SleeveHeight + ring > Ceiling) {
                return;
            }

            _drops.Add(new Path { Look = main.Look, Points = new List<Vector3Int> { joint + Vector3Int.forward * SleeveHeight, new(joint.x, joint.y, inside.z) }, Start = PipeEnd.Joint, End = PipeEnd.Joint, IsStartHidden = true, IsEndHidden = true, IsAtSleeve = true, Pipe = main.Pipe });
        }

        // Тройник на лице стены закрыл бы кольцо, в которое уходит магистраль, и сверху остался бы голый срез.
        // Поэтому труба выходит из тройника вверх, и кольцо стоит над ним
        private void RaiseSleeve(Path path) {
            Vector3Int joint = path.Points[^1];
            Path drop = _drops.FirstOrDefault(d => d.Points[0] == joint);
            if (drop == null) {
                _drops.Add(drop = new Path { Look = path.EndHost.Path.Look, Points = new List<Vector3Int> { joint, joint }, Start = PipeEnd.Joint, End = PipeEnd.Joint, IsStartHidden = true, IsEndHidden = true, IsAtSleeve = true, Pipe = path.Pipe });
            }

            drop.Points[0] += Vector3Int.forward * SleeveHeight;
        }

        // Магистраль выпрямила свой короткий шаг и ушла от отвода: он дотягивается до неё, иначе повис бы в воздухе
        private void ReachMoved(Path path) {
            const int farthest = 20;
            List<Vector3Int> points = path.Points;
            // Лежак канализации кончается своим раструбом
            if (path.Start != PipeEnd.Joint || path.StartHost != null || path.IsStartHidden || PipeSheet.HasSockets(path.Look) || GetAxis(points[0], points[1]) != PipeAxis.Across || GetLength(points[0], points[1]) <= farthest * 2 || _paths.Any(p => p.StartHost?.Path == path && p.StartHost.Point == points[0] || p.EndHost?.Path == path && p.EndHost.Point == points[0])) {
                return;
            }

            for (int away = 1; away <= farthest; away++) {
                foreach (int side in new[] { away, -away }) {
                    Vector3Int place = points[0] + Vector3Int.right * side;
                    if (FindHost(place, path) is { } host && host.Axis != PipeAxis.Across && host.Path.StartPipe?.Kind == path.StartPipe?.Kind && host.Path.StartPipe?.IsReturn == path.StartPipe?.IsReturn) {
                        // Врезка ищется с допуском, а конец нужен на самой оси
                        place.x = host.Path.Points.Select(p => p.x).OrderBy(x => Mathf.Abs(x - place.x)).First();
                        host.Point = points[0] = place;
                        host.IsReached = true;
                        path.StartHost = host;
                        return;
                    }
                }
            }
        }

        private void TrimEnds(Path path) {
            TrimToHost(path, path.StartHost);
            path.Points.Reverse();
            TrimToHost(path, path.EndHost);
            path.Points.Reverse();
        }

        private static bool IsOver(Path path, Host host) => host.Path.Radius > path.Radius && GetColumn(host, out int low, out int high) && path.Points.All(p => GetScreen(p) >= low - 2 && GetScreen(p) <= high + 2);

        // Шаг вбок короче колена исчезает, если конец трубы можно сдвинуть вдоль магистрали
        private void StraightenSides(Path path) {
            List<Vector3Int> points = path.Points;
            if (path.EndHost is not { Axis: PipeAxis.Across }) {
                return;
            }

            for (int i = points.Count - 2; i >= 0; i--) {
                int side = points[i].x - points[i + 1].x;
                if (side == 0 || Mathf.Abs(side) > PipeSheet.GetBend(path.Look) || i == points.Count - 2) {
                    continue;
                }

                int moved = points[i + 1].x;
                if (_paths.Any(p => p.StartHost?.Path == path && p.StartHost.Point.x == moved || p.EndHost?.Path == path && p.EndHost.Point.x == moved)) {
                    return;
                }

                for (int j = i + 1; j < points.Count; j++) {
                    points[j] += Vector3Int.right * side;
                }

                points.RemoveAt(i);
                if (i == 0) {
                    path.EndHost.Point += Vector3Int.right * side;
                    return;
                }

                path.EndHost.Point += Vector3Int.right * side;
                if (GetAxis(points[i - 1], points[i]) == GetAxis(points[i], points[i + 1]) && Vector3.Dot(points[i] - points[i - 1], points[i + 1] - points[i]) > 0f) {
                    points.RemoveAt(i);
                }

                return;
            }
        }

        // Две трубы последним отрезком идут одна в другой: вторая кончается там, где вошла в первую
        private void CutShared() {
            foreach (Path path in _paths.Where(p => p.End == PipeEnd.Joint)) {
                // Тонкая дошла до толстой и дальше повторяет её путь: видно только толстую
                int shared = _paths.Where(p => p != path && p.Radius > path.Radius).Select(p => CountShared(p.Points, path.Points)).DefaultIfEmpty().Max();
                if (shared > 2 && shared < path.Points.Count) {
                    path.Points.RemoveRange(path.Points.Count - shared + 1, shared - 1);
                }
            }

            foreach (Path path in _paths.Where(p => p.End == PipeEnd.Joint && p.Points.Count > 3)) {
                List<Vector3Int> points = path.Points;
                Vector3Int from = points[^3], corner = points[^2];
                foreach (Path other in _paths.Where(p => p != path && p.Look == path.Look && p.Points.Count > 2 && p.Points[^1] == points[^1] && p.Points[^2] == corner)) {
                    Vector3Int far = other.Points[^3];
                    if (GetAxis(far, corner) == GetAxis(from, corner) && Vector3.Dot(far - corner, from - corner) > 0f && GetLength(far, corner) > GetLength(from, corner)) {
                        points.RemoveRange(points.Count - 2, 2);
                        break;
                    }
                }
            }
        }

        // Спустилась чуть раньше магистрали и дошла до неё коротким шагом: спуск переносится к самой магистрали
        private static void DropAtTurn(Path path) {
            const int longest = 32;
            List<Vector3Int> points = path.Points;
            for (int turn = 0; turn < 2; turn++) {
                for (int i = 1; i < points.Count - 3; i++) {
                    if (GetAxis(points[i - 1], points[i]) == PipeAxis.Deep && GetAxis(points[i], points[i + 1]) == PipeAxis.Up && GetAxis(points[i + 1], points[i + 2]) == PipeAxis.Deep && GetAxis(points[i + 2], points[i + 3]) == PipeAxis.Across && GetLength(points[i + 1], points[i + 2]) <= longest && GetLength(points[i - 1], points[i]) > longest) {
                        points[i] = new Vector3Int(points[i].x, points[i + 2].y, points[i].z);
                        points.RemoveAt(i + 1);
                    }
                }

                points.Reverse();
            }
        }

        // Отвод от стояка делает по дороге шаг вглубь короче колена. Стояк ставим сразу в эту глубину
        private void LevelRiser(Path path) {
            const int longest = 32;
            if (path.Start != PipeEnd.Ceiling && path.End == PipeEnd.Ceiling) {
                Reverse(path);
            }

            List<Vector3Int> points = path.Points;
            int step = points.FindIndex(p => p.y != points[0].y);
            if (path.Start != PipeEnd.Ceiling || step < 3 || GetAxis(points[step - 2], points[step - 1]) != PipeAxis.Across || step + 1 < points.Count && GetAxis(points[step], points[step + 1]) != PipeAxis.Across) {
                return;
            }

            Vector3Int shift = Vector3Int.up * (points[step].y - points[0].y);
            bool isUsed = _paths.Any(p => p != path && new[] { p.Points[0], p.Points[^1] }.Any(e => Enumerable.Range(1, step - 1).Any(i => IsBetween(e, points[i - 1], points[i]))));
            if (Mathf.Abs(shift.y) > longest || isUsed || step + 1 < points.Count && (points[step + 1].x > points[step].x) != (points[step - 1].x > points[step - 2].x) || Enumerable.Range(0, step).Any(i => IsWall(points[i] + shift) != IsWall(points[i]))) {
                return;
            }

            for (int i = 0; i < step; i++) {
                points[i] += shift;
            }

            points.RemoveAt(step);
            if (step < points.Count && Vector3.Dot(points[step - 1] - points[step - 2], points[step] - points[step - 1]) > 0f) {
                points.RemoveAt(step - 1);
            }

            static bool IsBetween(Vector3Int point, Vector3Int from, Vector3Int to) => GetLength(from, point) + GetLength(point, to) <= GetLength(from, to) + 4;
        }

        // Сколько последних точек у труб общие
        private static int CountShared(List<Vector3Int> one, List<Vector3Int> two) {
            int count = 0;
            while (count < one.Count && count < two.Count && (one[^(count + 1)] - two[^(count + 1)]).sqrMagnitude <= 4) {
                count++;
            }

            return count;
        }

        // Труба пришла под потолком от зрителя и опускается к прибору за собой же: на экране виден обрубок над прибором.
        // Поэтому она идёт рядом и подходит к опуску коленом
        private void OpenDrop(Path path) {
            List<Vector3Int> points = path.Points;
            int corner = points.Count - 2, before = points.Count - 3, step = PipeSheet.GetBend(path.Look) * 2;
            if (path.End != PipeEnd.Device || before < 0 || !IsHidden(points, corner) || _paths.Any(p => p.StartHost?.Path == path || p.EndHost?.Path == path)) {
                return;
            }

            // Откуда начинается отвесная на экране часть
            int first = before;
            while (first > 0 && points[first - 1].x == points[corner].x) {
                first--;
            }

            if (first == 0 && path.Start != PipeEnd.Wall || first > 0 && GetLength(points[first - 1], points[first]) < step * 2 - 4) {
                return;
            }

            int[] sides = first > 0 ? new[] { System.Math.Sign(points[first - 1].x - points[first].x) } : new[] { -1, 1 };
            foreach (int side in sides) {
                Vector3Int shift = Vector3Int.right * (side * step);
                if (first == 0 && (IsWall(points[corner] + shift) || _paths.Any(p => p != path && IsAcross(p, points[corner] + shift)))) {
                    continue;
                }

                points.Insert(corner, points[corner] + shift);
                for (int i = first; i < corner; i++) {
                    points[i] += shift;
                }

                return;
            }
        }

        // Отвод часто подходит к магистрали выше или ниже неё и последние сантиметры идёт по той же отвесной линии экрана.
        // Нарисованный честно, он торчит за магистралью обрубком, поэтому кончается там, где впервые её касается
        private void TrimToHost(Path path, Host host) {
            const int inside = 22;
            List<Vector3Int> points = path.Points;
            if (host == null || points.Count < 2 || GetAxis(points[0], points[1]) == PipeAxis.Across) {
                return;
            }

            // Точки на одной отвесной линии экрана
            int last = 1;
            while (last + 1 < points.Count && points[last + 1].x == points[0].x) {
                last++;
            }

            int start = GetScreen(points[last]), end = GetScreen(points[0]);
            if (GetColumn(host, out int low, out int high)) {
                if (last < points.Count - 1 && start >= low + Clearance && start <= high - Clearance && GetPlace(host.Path, points[0].x, start) is { } side && (!IsWall(side) || !IsWall(points[last])) && !IsUsed(last)) {
                    if (!path.IsOnFace) {
                        AddSleeve(path, host.Path, points[last], side);
                    }

                    // Входит сбоку. Магистраль тут уже ушла в стену, а на экране место врезки перед ней
                    side = IsWall(side) ? new Vector3Int(side.x, points[last].y, start - points[last].y) : side;
                    if (path.IsOnFace && GetAxis(points[0], points[last]) == PipeAxis.Up) {
                        _drops.Add(new Path { Look = path.Look, Points = new List<Vector3Int> { points[last], points[0] }, Start = PipeEnd.Joint, End = PipeEnd.Joint, IsStartHidden = true, IsEndHidden = true, IsAtSleeve = true, Pipe = path.Pipe });
                    }

                    points.RemoveRange(0, last);
                    host.Point = side;
                    host.Axis = PipeAxis.Deep;
                    return;
                }

                // Лежит поверх магистрали: врезается в её ближний конец
                int entry = start < low ? low + inside : high - inside;
                if ((start < low && end > entry || start > high && end < entry) && high - low > inside * 2 && GetPlace(host.Path, points[0].x, entry) is { } place && !IsWall(place) && CutAt(entry)) {
                    host.Point = place;
                    host.Axis = GetColumnAxis(host.Path, place);
                } else if (start < low && end <= entry || start > high && end >= entry) {
                    // Подошла к самому концу магистрали под потолком и возвращается к нему отвесно
                    CutAt(end);
                }

                return;
            }

            if (host.Axis == PipeAxis.Across) {
                if (last < points.Count - 1 && Mathf.Abs(start - end) <= host.Path.Radius && !IsUsed(last)) {
                    // Уже подошла вбок к самой магистрали, крюк у стены за ней не нужен
                    points.RemoveRange(0, last);
                    return;
                }

                CutAt(end);
            }

            // Отрезает всё, что после первого касания строки row
            bool CutAt(int row) {
                for (int i = last; i > 0; i--) {
                    int from = GetScreen(points[i]), to = GetScreen(points[i - 1]);
                    if (from == row || (from < row) == (to < row) && to != row) {
                        continue;
                    }

                    if (i == 1 && to == row) {
                        return false;
                    }

                    Vector3Int cut = points[i];
                    cut[(int)GetAxis(points[i], points[i - 1])] += row - from;
                    if (IsUsed(i - 1) || HasBranch(cut, points[i - 1])) {
                        return false;
                    }

                    points.RemoveRange(0, i);
                    points.Insert(0, cut);
                    return true;
                }

                return false;
            }

            // На отрезаемой части врезана третья труба
            bool IsUsed(int count) => Enumerable.Range(1, count).Any(i => HasBranch(points[i - 1], points[i]));
            bool HasBranch(Vector3Int from, Vector3Int to) => _paths.Any(p => p != path && p != host.Path && (IsOn(p.StartHost, from, to) || IsOn(p.EndHost, from, to)));

            bool IsOn(Host other, Vector3Int from, Vector3Int to) {
                if (other == null || other.Path != path || (other.Point - points[0]).sqrMagnitude <= 12) {
                    return false;
                }

                Vector3Int low = Vector3Int.Min(from, to) - Vector3Int.one * 2, high = Vector3Int.Max(from, to) + Vector3Int.one * 2, at = other.Point;
                return at.x >= low.x && at.x <= high.x && at.y >= low.y && at.y <= high.y && at.z >= low.z && at.z <= high.z;
            }
        }

        private static int GetScreen(Vector3Int point) => point.y + point.z;

        // Какой кусок отвесной линии занимает магистраль у места врезки
        private static bool GetColumn(Host host, out int low, out int high) {
            low = high = GetScreen(host.Point);
            List<Vector3Int> points = host.Path.Points;
            bool isFound = false;
            for (bool isChanged = true; isChanged;) {
                isChanged = false;
                for (int i = 1; i < points.Count; i++) {
                    int from = Mathf.Min(GetScreen(points[i - 1]), GetScreen(points[i])), to = Mathf.Max(GetScreen(points[i - 1]), GetScreen(points[i]));
                    if (Mathf.Abs(points[i].x - host.Point.x) > 2 || points[i].x != points[i - 1].x || from > high + 2 || to < low - 2 || from >= low && to <= high) {
                        continue;
                    }

                    (low, high) = (Mathf.Min(low, from), Mathf.Max(high, to));
                    isFound = isChanged = true;
                }
            }

            // Ступенька уклона на лежаке — ещё не отвесный кусок
            return isFound && high - low >= host.Path.Radius * 2;
        }

        private static Vector3Int? GetPlace(Path path, int x, int row) {
            for (int i = 1; i < path.Points.Count; i++) {
                Vector3Int from = path.Points[i - 1], to = path.Points[i];
                if (from.x == to.x && Mathf.Abs(from.x - x) <= 2 && row >= Mathf.Min(GetScreen(from), GetScreen(to)) && row <= Mathf.Max(GetScreen(from), GetScreen(to))) {
                    from[(int)GetAxis(from, to)] += row - GetScreen(from);
                    return from;
                }
            }

            return null;
        }

        private static PipeAxis GetColumnAxis(Path path, Vector3Int place) {
            for (int i = 1; i < path.Points.Count; i++) {
                Vector3Int low = Vector3Int.Min(path.Points[i - 1], path.Points[i]), high = Vector3Int.Max(path.Points[i - 1], path.Points[i]);
                if (low.x == high.x && low.x == place.x && place.y >= low.y && place.y <= high.y && place.z >= low.z && place.z <= high.z) {
                    return GetAxis(low, high);
                }
            }

            return PipeAxis.Deep;
        }

        // Стояки, уходящие в потолок рядом: на экране они ложатся друг на друга и на свои же трубы.
        // Здесь их разводят в стороны, а сверху закрывают одной плитой
        private void ArrangeRisers() {
            const int near = 48;
            List<Riser> risers = new();
            // Стояк у трубы один: если в потолок уходят оба конца, разводится первый
            foreach (Path path in _paths) {
                if (path.Points.Count > 1 && path.Start == PipeEnd.Ceiling && GetAxis(path.Points[0], path.Points[1]) == PipeAxis.Up) {
                    risers.Add(new Riser { Path = path });
                } else if (path.Points.Count > 1 && path.End == PipeEnd.Ceiling && GetAxis(path.Points[^1], path.Points[^2]) == PipeAxis.Up) {
                    Reverse(path);
                    risers.Add(new Riser { Path = path });
                }
            }

            risers.RemoveAll(r => _paths.Any(p => IsAtRiser(p.StartHost, r) || IsAtRiser(p.EndHost, r)));
            List<Riser> doubled = risers.Where(r => r.Path.EndHost != null && r.Path.Points.All(p => p.x == r.Top.x) && GetColumn(r.Path.EndHost, out _, out _)).ToList();
            risers.RemoveAll(doubled.Contains);
            foreach (List<Riser> stack in Split(risers.Where(r => !r.IsLoop), 7)) {
                SpreadStack(stack);
            }

            foreach (List<Riser> bundle in Split(risers.Where(r => r.IsLoop), 26)) {
                if (NestLoops(bundle)) {
                    continue;
                }

                // Шагнуть некуда: сам стояк за трубой не нужен, она уходит вверх через кольцо
                bundle.ForEach(r => r.Path.Points.RemoveAt(0));
                risers.RemoveAll(bundle.Contains);
            }

            doubled.ForEach(StepAside);
            _paths.ForEach(LeaveForeign);
            _paths.ForEach(LeaveFarRiser);
            // Над срезом стены чашка или нет, видно только на её окончательной высоте
            Dictionary<Path, int> heights = risers.ToDictionary(r => r.Path, r => r.Top.z);
            foreach (List<Riser> bundle in Split(risers.Where(r => !IsWall(r.Top)), 24)) {
                Level(bundle);
            }

            _paths.ForEach(LeaveCutWall);
            foreach (Riser riser in risers) {
                riser.Path.Points[0] = new Vector3Int(riser.Top.x, riser.Top.y, heights[riser.Path]);
            }

            foreach (List<Riser> bundle in Split(risers.Where(r => !IsWall(r.Top)), 24)) {
                Level(bundle);
                if (bundle.Count > 1) {
                    _plates.Add(bundle.Select(r => (r.Top, r.Path.Radius)).ToList());
                }
            }

            static void Level(List<Riser> bundle) {
                int top = bundle.Max(r => GetScreen(r.Top));
                foreach (Riser riser in bundle) {
                    riser.Path.Points[0] += Vector3Int.forward * (top - GetScreen(riser.Top));
                }
            }

            static bool IsAtRiser(Host host, Riser riser) => host is { IsReached: false } && host.Path == riser.Path && host.Point.x == riser.Top.x && Mathf.Abs(host.Point.y - riser.Top.y) < Size;

            // Соседние по экрану
            List<List<Riser>> Split(IEnumerable<Riser> all, int step) {
                List<List<Riser>> found = new();
                foreach (Riser riser in all.OrderBy(r => r.Top.x).ThenBy(r => r.Top.y)) {
                    List<Riser> bundle = found.LastOrDefault(b => riser.Top.x - b[^1].Top.x <= step && b.All(r => Mathf.Abs(r.Top.y - riser.Top.y) <= near) && !IsWall((riser.Top + b[^1].Top) / 2));
                    if (bundle == null) {
                        found.Add(bundle = new List<Riser>());
                    }

                    bundle.Add(riser);
                }

                return found;
            }
        }

        // Стояк врезан сверху в трубу, идущую вглубь: на экране он лежит на ней же, поэтому подходит к ней сбоку
        private void StepAside(Riser riser) {
            Path path = riser.Path;
            if (path.EndHost == null) {
                // Труба, в которую он врезан, сама убрана
                _paths.Remove(path);
                _removed.Add(path);
                return;
            }

            Vector3Int from = path.EndHost.Point;
            foreach (int side in new[] { 24, -24, 36, -36 }.OrderBy(s => IsOverSideWall(new Vector3Int(from.x + s, from.y, riser.Top.z)))) {
                Vector3Int place = from + Vector3Int.right * side;
                if (!IsWall(place) && !_paths.Any(p => p != path && p != path.EndHost.Path && IsAcross(p, place))) {
                    path.Points = new List<Vector3Int> { new(place.x, place.y, riser.Top.z), place, from };
                    return;
                }
            }

            if (DropToMain(path)) {
                return;
            }

            // Сбоку места нет, но над врезкой своих труб нет: стояк и на месте читается
            if (IsClear(path)) {
                return;
            }

            if (StepAlong(path)) {
                return;
            }

            // Стояк целиком на своей же трубе: чашка поверх неё ничего не объясняет. Без стояка магистраль кончается у своей врезки
            Path main = path.EndHost.Path;
            Remove(path);
            TrimEnds(main);
        }

        // Стояк целиком лежит на своей же магистрали, уходящей вглубь. Врезка едет вдоль неё, пока рядом не найдётся просвет
        private bool StepAlong(Path path) => StepAlong(path, true) || StepAlong(path, false);

        // isStrict — чашка не ложится и на лежачие трубы и на срез боковой стены
        private bool StepAlong(Path path, bool isStrict) {
            const int farthest = 160, step = 8, nearest = 14, widest = 40;
            Vector3Int from = path.EndHost.Point, top = path.Points[0];
            for (int along = 0; along <= farthest; along += step) {
                foreach (int y in new[] { top.y + along, top.y - along }) {
                    Vector3Int joint = new(from.x, y, path.Points[1].z);
                    if (FindHost(joint, path) is not { Axis: PipeAxis.Deep } host || host.Path != path.EndHost.Path || !IsRoom(joint)) {
                        continue;
                    }

                    // У края магистрали чашка рядом с ней читается, а колено не лезет на соседние трубы
                    for (int side = nearest; side <= widest; side++) {
                        foreach (int shift in new[] { side, -side }) {
                            Vector3Int place = joint + Vector3Int.right * shift;
                            List<Vector3Int> points = new() { new Vector3Int(place.x, y, top.z), place, joint };
                            if (!IsRoom(place) || !IsFree(path, points, place.x, 1) || isStrict && (IsOnLevel(path, points[0]) || IsAtSide(points[0]) || IsUnderCup(path, place, joint))) {
                                continue;
                            }

                            path.Points = points;
                            path.EndHost = host;
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        private bool IsAtSide(Vector3Int top) {
            const int half = 9;
            return new[] { half, -half }.Any(s => !IsRoom(top + Vector3Int.right * s) || IsOverSideWall(top + Vector3Int.right * s));
        }

        // Отвод прошёл бы под чужой чашкой, и стояк упёрся бы в её плиту
        private bool IsUnderCup(Path path, Vector3Int from, Vector3Int to) {
            const int half = 9, height = 14;
            return _paths.Any(p => p != path && p.Start == PipeEnd.Ceiling && Mathf.Abs(GetScreen(p.Points[0]) - GetScreen(from)) < height && p.Points[0].x > Mathf.Min(from.x, to.x) - half && p.Points[0].x < Mathf.Max(from.x, to.x) + half);
        }

        private bool IsOnLevel(Path path, Vector3Int top) {
            const int half = 9;
            return _paths.Any(p => p != path && Enumerable.Range(1, p.Points.Count - 1).Any(i => GetAxis(p.Points[i - 1], p.Points[i]) == PipeAxis.Across && Mathf.Abs(GetScreen(p.Points[i]) - GetScreen(top)) < p.Radius + half && Mathf.Min(p.Points[i - 1].x, p.Points[i].x) < top.x + half && Mathf.Max(p.Points[i - 1].x, p.Points[i].x) > top.x - half));
        }

        // Стояк стоит в дальней стене и выходит из неё прямо за магистралью: на экране его нет совсем.
        // Он встаёт перед стеной, как соседи, у своей врезки или в ближайшем просвете вдоль магистрали
        private void LeaveFarRiser(Path path) {
            const int farthest = 48, tee = 18, longest = 16;
            List<Vector3Int> points = path.Points;
            bool isBehind = path.Start == PipeEnd.Ceiling && !PipeSheet.IsCable(path.Look) && points.Count > 2 && path.EndHost is { Axis: PipeAxis.Across } && GetAxis(points[^2], points[^1]) == PipeAxis.Deep && points[^2].y > points[^1].y && GetLength(points[^2], points[^1]) < Size && points.Take(points.Count - 1).All(IsWall);
            if (!isBehind || !IsRoom(points[^1])) {
                return;
            }

            Host main = path.EndHost;
            // Магистраль кончается у этой врезки и может чуть вытянуться за ней
            bool isLast = main.Path.Points[0] == points[^1] || main.Path.Points[^1] == points[^1];
            for (int away = 0; away <= farthest; away++) {
                foreach (int shift in new[] { away, -away }) {
                    Vector3Int joint = points[^1] + Vector3Int.right * shift;
                    List<Vector3Int> moved = new() { new Vector3Int(joint.x, joint.y, points[0].z), joint };
                    // Чужой тройник на той же магистрали не должен слиться с этим
                    bool isTaken = _paths.Any(p => p != path && new[] { p.StartHost, p.EndHost }.Any(h => h?.Path == main.Path && Mathf.Abs(h.Point.x - joint.x) < tee));
                    bool isOnMain = FindHost(joint, path)?.Path == main.Path;
                    if (isTaken || !IsRoom(joint) || !isOnMain && (!isLast || away > longest) || !IsFree(path, moved, joint.x, 1)) {
                        continue;
                    }

                    if (!isOnMain) {
                        StretchTo(path, points[^1], shift);
                    }

                    path.Points = moved;
                    main.Point = joint;
                    return;
                }
            }
        }

        // Стояк вошёл в угол отвода, который тут же опускается в лежак. Отвод прошёл бы поверх лежака без тройника,
        // поэтому стояк сам доходит до лежака сверху, а отвод начинается под ним
        private bool DropToMain(Path path) {
            Path branch = path.EndHost.Path;
            Host main = branch.EndHost;
            if (main is not { Axis: PipeAxis.Across } || !PipeSheet.HasSockets(path.Look) || path.Points.Count != 2 || branch.Points[^1].x != path.Points[1].x || branch.Points[^1].y != path.Points[1].y || GetAxis(branch.Points[^1], branch.Points[^2]) != PipeAxis.Up) {
                return false;
            }

            path.Points[1] = branch.Points[^1];
            path.EndHost = new Host { Path = main.Path, Axis = main.Axis, Point = main.Point };
            TrimEnds(branch);
            return true;
        }

        // Чашка на чужой трубе, видной и выше и ниже неё, читается врезкой. Подъём отходит в просвет рядом, а если его нет,
        // отвод уходит в боковую стену, в которой стоит его стояк
        private void LeaveForeign(Path path) {
            const int farthest = 32;
            List<Vector3Int> points = path.Points;
            int turn = points.FindIndex(p => p.x != points[0].x);
            // Прямой стояк переезжает вместе с врезкой вдоль своей магистрали
            bool isStraight = turn < 0 && points.Count == 2 && path.EndHost is { Axis: PipeAxis.Across };
            if (path.Start != PipeEnd.Ceiling || PipeSheet.IsCable(path.Look) || turn < 2 && !isStraight || GetAxis(points[0], points[1]) != PipeAxis.Up || IsWall(points[0]) || !IsOverForeign(path, points[0].x)) {
                return;
            }

            if (isStraight) {
                Slide(path);
                return;
            }

            int side = System.Math.Sign(points[0].x - points[turn].x), length = Mathf.Abs(points[0].x - points[turn].x), least = PipeSheet.GetBend(path.Look) * 2 + Size / 2;
            foreach (int gap in new[] { 3, 1 }) {
                for (int away = 1; away <= farthest; away++) {
                    foreach (int shift in new[] { -away, away }) {
                        Vector3Int step = Vector3Int.right * (side * shift);
                        if (length + shift < Mathf.Min(least, length) || points.Take(turn).Any(p => !IsRoom(p + step)) || !IsFree(path, points[0].x + step.x, gap)) {
                            continue;
                        }

                        for (int i = 0; i < turn; i++) {
                            points[i] += step;
                        }

                        return;
                    }
                }
            }

            // Свободного места нет, а стояк в данных стоит в боковой стене
            Vector3Int corner = points[turn - 1], inside = corner;
            while (IsRoom(inside)) {
                inside += Vector3Int.right * (side * Size);
            }

            Vector3 origin = (path.StartPipe.Start == PipeEnd.Ceiling ? path.StartPipe.Way[0] : path.StartPipe.Way[^1]) * Size;
            if (GetCell(Mathf.RoundToInt(origin.x)) == GetCell(inside.x) && IsSideWall(inside) && turn == 2) {
                points[1] = new Vector3Int(GetCell(inside.x) * Size - side * Half, corner.y, corner.z);
                points.RemoveAt(0);
                path.Start = PipeEnd.Wall;
            }
        }

        private void Slide(Path path) {
            const int farthest = 16;
            for (int away = 1; away <= farthest; away++) {
                foreach (int shift in new[] { away, -away }) {
                    Vector3Int step = Vector3Int.right * shift;
                    bool isOnMain = path.EndHost.Path.Points.Contains(path.Points[1]) || FindHost(path.Points[1] + step, path)?.Path == path.EndHost.Path;
                    if (!isOnMain || path.Points.Any(p => !IsRoom(p + step)) || !IsFree(path, path.Points[0].x + shift, 1)) {
                        continue;
                    }

                    StretchTo(path, path.Points[1], shift);
                    path.Points[0] += step;
                    path.Points[1] += step;
                    path.EndHost.Point += step;
                    return;
                }
            }
        }

        // На экране чашка легла на срез боковой стены, хотя стояк висит в комнате перед ней, и выглядит приклеенной к торцу.
        // Стояк отходит до края стены: его отвод укорачивается, вытягивается или заходит к магистрали с другой стороны
        private void LeaveCutWall(Path path) {
            const int farthest = 72, step = 8;
            List<Vector3Int> points = path.Points;
            if (path.Start != PipeEnd.Ceiling || PipeSheet.IsCable(path.Look) || points.Count < 2 || GetAxis(points[0], points[1]) != PipeAxis.Up || IsWall(points[0]) || !IsCupOnCut(path, points[0].x)) {
                return;
            }

            int x = points[0].x, turn = points.FindIndex(p => p.x != x);
            bool isStraight = turn < 0 && points.Count == 2 && path.EndHost is { Axis: PipeAxis.Across };
            if (turn < 0 && !isStraight) {
                return;
            }

            if (!isStraight && MoveWhole(path, turn)) {
                return;
            }

            int count = isStraight ? 1 : turn, end = isStraight ? x : points[turn].x, least = Mathf.Min(PipeSheet.GetBend(path.Look) * 2, Mathf.Abs(end - x));
            Vector3Int corner = points[isStraight ? 1 : turn - 1];
            IEnumerable<int> shifts = Enumerable.Range(1, farthest).SelectMany(away => new[] { away, -away });
            foreach (int shift in shifts.OrderBy(s => !isStraight && GetNewSteps(x + s).Any(IsOverSideWall)).ThenBy(s => IsOnLevel(path, points[0] + Vector3Int.right * s)).ThenBy(Mathf.Abs)) {
                Vector3Int side = Vector3Int.right * shift;
                bool isFar = isStraight ? FindHost(corner + side, path)?.Path != path.EndHost.Path : Mathf.Abs(x + shift - end) < least || GetNewSteps(x + shift).Any(p => !IsRoom(p));
                if (isFar || points.Take(count).Any(p => !IsRoom(p + side)) || IsCupOnCut(path, x + shift) || IsStemOnCut(path, x + shift) || HasBranch(x + shift, end) || !IsFree(path, x + shift, 1)) {
                    continue;
                }

                for (int i = 0; i < (isStraight ? 2 : count); i++) {
                    points[i] += side;
                }

                if (isStraight) {
                    path.EndHost.Point += side;
                }

                return;
            }

            // Где отвод пройдёт, если стояк встанет в place, а раньше не проходил
            IEnumerable<Vector3Int> GetNewSteps(int place) {
                int from = (place - end) * (x - end) < 0 ? end : x;
                bool isShorter = from == x && Mathf.Abs(place - end) < Mathf.Abs(x - end);
                return isShorter ? Enumerable.Empty<Vector3Int>() : Enumerable.Range(0, Mathf.Abs(place - from) / step + 1).Select(i => new Vector3Int(from + System.Math.Sign(place - from) * i * step, corner.y, corner.z));
            }

            // К сдвигаемой части врезан кто-то ещё
            bool HasBranch(int from, int to) => _paths.Any(p => p != path && new[] { p.StartHost, p.EndHost }.Any(h => h?.Path == path && h.Point.y == corner.y && (h.Point.x == x || h.Point.x < Mathf.Max(x, to) && h.Point.x > Mathf.Min(x, to) && (h.Point.x - from) * (h.Point.x - to) >= 0)));
        }

        // Отвод слишком короткий, чтобы его сжать: вся труба переезжает вдоль лежака, в который она врезана
        private bool MoveWhole(Path path, int turn) {
            const int farthest = 24, shortest = 32, tee = 18, gap = 2;
            List<Vector3Int> points = path.Points;
            int main = points[turn].x;
            if (Mathf.Abs(points[0].x - main) > shortest || points.Skip(turn).Any(p => p.x != main) || path.EndHost is not { Axis: PipeAxis.Across } host || _paths.Any(p => p.StartHost?.Path == path || p.EndHost?.Path == path)) {
                return false;
            }

            for (int away = 1; away <= farthest; away++) {
                foreach (int shift in new[] { away, -away }) {
                    Vector3Int side = Vector3Int.right * shift;
                    bool isTaken = _paths.Any(p => p != path && new[] { p.StartHost, p.EndHost }.Any(h => h?.Path == host.Path && Mathf.Abs(h.Point.x - host.Point.x - shift) < tee));
                    if (isTaken || points.Any(p => IsRoom(p) && !IsRoom(p + side)) || IsCupOnCut(path, points[0].x + shift) || IsStemOnCut(path, points[0].x + shift) || FindHost(host.Point + side, path)?.Path != host.Path || !IsFree(path, points[0].x + shift, 1) || !IsMainFree(shift)) {
                        continue;
                    }

                    for (int i = 0; i < points.Count; i++) {
                        points[i] += side;
                    }

                    host.Point += side;
                    return true;
                }
            }

            return false;

            // К соседям труба не подходит ближе, чем стояла, если просвета между ними нет
            bool IsMainFree(int shift) {
                int low = points.Skip(turn).Min(GetScreen), high = points.Skip(turn).Max(GetScreen);
                return _paths.All(p => p == path || !GetUprights(p).Any(u => u.Low < high && u.High > low && Mathf.Abs(u.X - main - shift) < Mathf.Min(p.Radius + path.Radius + gap, Mathf.Abs(u.X - main))));
            }
        }

        private bool IsCupOnCut(Path path, int x) {
            const int flange = 5;
            return IsOnCut(x, path.Radius + flange, GetScreen(path.Points[0]));
        }

        private bool IsStemOnCut(Path path, int x) {
            int top = GetScreen(path.Points[0]), low = path.Points.TakeWhile(p => p.x == path.Points[0].x).Min(GetScreen);
            return Enumerable.Range(0, (top - low) / Half + 1).Any(i => IsOnCut(x, path.Radius + 1, top - i * Half));
        }

        private bool IsOnCut(int x, int half, int row) => IsSideWall(new Vector3Int(x - half, row, 0)) || IsSideWall(new Vector3Int(x + half - 1, row, 0));

        // Стояк целиком стоит на чужой трубе, которая видна по обе стороны от его чашки
        private bool IsOverForeign(Path path, int x) {
            const int seen = 20;
            int top = GetScreen(path.Points[0]);
            return _paths.Any(p => !IsSameNetwork(p, path) && GetUprights(p).Any(u => Mathf.Abs(u.X - x) < p.Radius + path.Radius && u.Low < top - seen && u.High > top + seen));
        }

        // Ни чашка, ни сам подъём не касаются других отвесных труб
        private bool IsFree(Path path, int x, int gap) => IsFree(path, path.Points, x, gap);

        private bool IsFree(Path path, List<Vector3Int> points, int x, int gap) {
            const int flange = 5, height = 8;
            int top = GetScreen(points[0]) + height, low = points.TakeWhile(p => p.x == points[0].x).Min(GetScreen) - path.Radius;
            return _paths.All(p => p == path || !GetUprights(p).Any(u => Mathf.Abs(u.X - x) < p.Radius + path.Radius + flange + gap && u.Low < top && u.High > low));
        }

        private static bool IsSameNetwork(Path path, Path other) => path.Pipe.Kind == other.Pipe.Kind && path.Pipe.IsReturn == other.Pipe.IsReturn;

        // Отвесные на экране куски трубы
        private static IEnumerable<(int X, int Low, int High)> GetUprights(Path path) {
            for (int i = 1; i < path.Points.Count; i++) {
                int from = GetScreen(path.Points[i - 1]), to = GetScreen(path.Points[i]);
                if (path.Points[i - 1].x == path.Points[i].x) {
                    yield return (path.Points[i].x, Mathf.Min(from, to), Mathf.Max(from, to));
                }
            }
        }

        // Видна ли труба, стоящая в одном столбце экрана со своей сетью
        private bool IsClear(Path path) {
            const int least = 8;
            List<Path> own = _paths.Where(p => p != path && IsSameNetwork(p, path)).ToList();
            int x = path.Points[0].x, low = path.Points.Min(GetScreen), high = path.Points.Max(GetScreen);
            return Enumerable.Range(low, high - low + 1).Count(row => own.All(p => GetPlace(p, x, row) == null)) > least;
        }

        // Без тройника на пересечении трубы выглядели бы чужими
        private void AddCrossings() {
            const int socket = 1;
            foreach ((Host level, Host under) in _crossings.Where(c => _paths.Contains(c.Level.Path) && _paths.Contains(c.Under.Path))) {
                Mark(level.Path, level.Point);
                AddPart(level.Path, level.Point, PipeSheet.GetPart(PipePart.Tee, PipeAxis.Across), PipeRank.Tee);
                AddPart(under.Path, level.Point + Vector3Int.back * (level.Path.Radius + socket), PipeSheet.GetPart(PipePart.Joint, PipeAxis.Up), PipeRank.Joint);
            }
        }

        private void Remove(Path path) {
            _paths.Remove(path);
            _removed.Add(path);
            foreach (Path other in _paths) {
                other.StartHost = other.StartHost?.Path == path ? null : other.StartHost;
                other.EndHost = other.EndHost?.Path == path ? null : other.EndHost;
            }
        }

        // Стояки друг за другом: чем ниже на экране уходит труба, тем дальше её стояк от поворота
        private void SpreadStack(List<Riser> stack) {
            const int step = 13;
            if (stack.Count < 2) {
                return;
            }

            int turn = stack.Select(r => r.Turn).FirstOrDefault(t => t != 0), shift = 0;
            foreach (Riser riser in stack.OrderByDescending(r => r.Leave)) {
                int side = turn > 0 ? -shift : shift;
                if (side != 0 && IsWall(riser.Top + Vector3Int.right * side)) {
                    return;
                }

                List<Vector3Int> points = riser.Path.Points;
                int x = points[0].x;
                for (int i = 0; i < points.Count && points[i].x == x; i++) {
                    points[i] += Vector3Int.right * side;
                    if (i == points.Count - 1 && riser.Path.EndHost != null) {
                        riser.Path.EndHost.Point += Vector3Int.right * side;
                    }
                }

                shift += step;
            }
        }

        // Труба под потолком пришла к зрителю и ушла вверх. На экране стояк лёг бы на неё же,
        // поэтому перед подъёмом она делает шаг в сторону. Соседние петли вложены одна в другую
        private bool NestLoops(List<Riser> bundle) {
            const int step = 12;
            foreach (int first in new[] { 22, 36, 50, 64, 78 }) {
                foreach (int side in new[] { 1, -1 }) {
                    List<Riser> order = side > 0 ? Enumerable.Reverse(bundle).ToList() : bundle;
                    int edge = order[0].Top.x;
                    List<Vector3Int> places = order.Select((r, i) => new Vector3Int(edge + side * (first + step * i), r.Path.Points[1].y - step * i, r.Path.Points[1].z)).ToList();
                    if (places.Any(p => Enumerable.Range(0, Mathf.Abs(p.x - edge) / Half + 1).Any(i => !IsRoom(new Vector3Int(edge + side * i * Half, p.y, 0))) || !IsRoom(p) || _paths.Any(o => bundle.All(r => r.Path != o) && IsAcross(o, p)))) {
                        continue;
                    }

                    for (int i = 0; i < order.Count; i++) {
                        List<Vector3Int> points = order[i].Path.Points;
                        int top = points[0].z;
                        points[1] = new Vector3Int(points[1].x, places[i].y, points[1].z);
                        points[0] = places[i];
                        points.Insert(0, new Vector3Int(places[i].x, places[i].y, top));
                    }

                    return true;
                }
            }

            return false;
        }

        // Чужая труба не пересекает кран на экране и не кончается у самого корпуса. Кабели обходят краны сами
        private bool IsTapFree(Path path, PipeAxis axis, Vector3Int place, int gap) {
            const int body = 7, side = 6;
            Vector2Int half = axis == PipeAxis.Across ? new Vector2Int(body + gap, side) : new Vector2Int(side, body + gap), at = ToScreen(place);
            // Без лямбд: место крана ищут перебором, и каждый раз среди всех труб подвала
            foreach (Path other in _paths) {
                if (other == path || PipeSheet.IsCable(other.Look)) {
                    continue;
                }

                for (int i = 1; i < other.Points.Count; i++) {
                    Vector2Int from = ToScreen(other.Points[i - 1]), to = ToScreen(other.Points[i]), low = Vector2Int.Min(from, to), high = Vector2Int.Max(from, to);
                    Vector2Int thick = from.x == to.x ? new Vector2Int(other.Radius, 0) : new Vector2Int(0, other.Radius);
                    if (low.x - thick.x < at.x + half.x && high.x + thick.x > at.x - half.x && low.y - thick.y < at.y + half.y && high.y + thick.y > at.y - half.y) {
                        return false;
                    }
                }
            }

            return true;
        }

        // Рядом с этим местом под потолком висит другая труба
        private static bool IsAcross(Path other, Vector3Int place) {
            const int clearance = 12;
            for (int i = 1; i < other.Points.Count; i++) {
                Vector3Int low = Vector3Int.Min(other.Points[i - 1], other.Points[i]), high = Vector3Int.Max(other.Points[i - 1], other.Points[i]);
                if (high.z > LowHeight * 2 && place.x > low.x - clearance && place.x < high.x + clearance && place.y > low.y - Size && place.y < high.y + Size) {
                    return true;
                }
            }

            return false;
        }

        // Общая плита над пучком стояков, лист тот же, что у полок
        private void AddPlates() {
            const int side = 5;
            foreach (List<(Vector3Int Top, int Radius)> plate in _plates) {
                int left = plate.Min(p => p.Top.x - p.Radius) - side, right = plate.Max(p => p.Top.x + p.Radius) + side, low = GetScreen(plate[0].Top) - 1;
                Vector3Int front = plate.OrderBy(p => p.Top.y).First().Top;
                Add(new RectInt(PipeSheet.Shelf.position, new Vector2Int(right - left, PipeSheet.Shelf.height)), new Vector2Int(left, low), front, PipeRank.Tap);
                Add(PipeSheet.ShelfEnd, new Vector2Int(left, low), front, PipeRank.Tap);
                Add(PipeSheet.ShelfEnd, new Vector2Int(right - 1, low), front, PipeRank.Tap);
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
            const int squeeze = 3;
            // Сколько отрезать от начала и конца каждого куска под колено
            int[] starts = new int[last], ends = new int[last];
            bool[] folded = new bool[last], turned = new bool[last + 1];
            for (int i = 1; i < last; i++) {
                turned[i] |= Fold(i, i - 1, i + 1) || Fold(i, i, i - 1);
            }

            for (int i = 1; i < last; i++) {
                if (turned[i]) {
                    continue;
                }

                PipeAxis before = GetAxis(points[i - 1], points[i]), after = GetAxis(points[i], points[i + 1]);
                if (IsThrough(i)) {
                    Mark(path, points[i]);
                    continue;
                }

                bool isSmooth = (GetFree(i - 1) + squeeze >= bend || i > 1 && IsThrough(i - 1)) && (GetFree(i) + squeeze >= bend || i < last - 1 && IsThrough(i + 1));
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

            starts[0] = path.IsStartHidden ? 0 : AddEnd(path, points[0], points[1], path.Start, path.StartHost, IsHidden(points, 0));
            ends[last - 1] = path.IsEndHidden ? 0 : AddEnd(path, points[last], points[last - 1], path.End, path.EndHost, IsHidden(points, last - 1));
            for (int i = 0; i < last; i++) {
                PipeAxis axis = GetAxis(points[i], points[i + 1]);
                if (IsStep(i) || folded[i]) {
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
                // На кольцо над тройником тень его же трубы не ложится
                Vector3Int shaded = path.IsAtSleeve ? points[i] + step * SleeveHeight : points[i];
                if (shaded != points[i + 1]) {
                    AddShadow(new Run(path, axis, shaded, points[i + 1]));
                }
            }

            if (path.IsAtSleeve) {
                AddPart(path, points[0] + Vector3Int.up + Vector3Int.back, PipePart.WallHole, PipeRank.Hole);
            }

            AddTaps(path);

            // Труба поднялась и вернулась вниз перед собой же: на экране над поворотом торчал бы обрубок.
            // Поэтому она поворачивает сразу, а короткая нога не рисуется
            bool Fold(int corner, int longLeg, int turn) {
                int shortLeg = longLeg == corner ? corner - 1 : corner, far = longLeg == corner ? corner + 1 : corner - 1, beyond = turn + (turn - corner);
                if (beyond < 0 || beyond > last || turned[corner] || turned[turn] || folded[longLeg]) {
                    return false;
                }

                Vector3Int toLong = points[far] - points[corner], toShort = points[turn] - points[corner], toBeyond = points[beyond] - points[turn];
                int left = GetLength(points[corner], points[far]) - GetLength(points[corner], points[turn]);
                if (toLong.x != 0 || toShort.x != 0 || toBeyond.x == 0 || (toLong.y + toLong.z > 0) != (toShort.y + toShort.z > 0) || left < bend + squeeze || GetLength(points[turn], points[beyond]) < bend * 2) {
                    return false;
                }

                int cut = GetLength(points[corner], points[turn]) + AddTurn(path, points[turn], toLong, toBeyond, GetAxis(points[corner], points[far]), PipeAxis.Across, true);
                Mark(path, points[corner]);
                folded[shortLeg] = turned[turn] = true;
                if (longLeg == corner) {
                    starts[corner] = cut;
                    ends[turn - 1] = bend;
                } else {
                    ends[longLeg] = cut;
                    starts[turn] = bend;
                }

                return true;
            }

            // Отвесная труба делает у самого колена короткий шаг вглубь: на экране она прямая, и колено нужно одно, большое
            bool IsThrough(int i) {
                Vector3Int before = points[i - 1] - points[i], after = points[i + 1] - points[i];
                if (before.x != 0 || after.x != 0 || before.y + before.z > 0 == after.y + after.z > 0 || GetLength(points[i - 1], points[i + 1]) < bend) {
                    return false;
                }

                return i > 1 && points[i - 2].x != points[i - 1].x && IsShort(before) || i < last - 1 && points[i + 2].x != points[i + 1].x && IsShort(after);
            }

            bool IsShort(Vector3Int leg) => Mathf.Abs(leg.y) + Mathf.Abs(leg.z) < bend * 2;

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

        // Лежак у пола повернул вниз в дальнем своём конце: спуска за ним не видно, остаётся труба, которая входит в кольцо
        private static void HideFarDrop(List<Vector3Int> points, PipeEnd end) {
            if (end == PipeEnd.Floor && points.Count > 2 && GetAxis(points[0], points[1]) == PipeAxis.Up && points[1].z <= LowHeight && GetAxis(points[1], points[2]) == PipeAxis.Deep && points[2].y < points[1].y) {
                points.RemoveAt(0);
            }
        }

        // Возвращает, сколько трубы не рисовать у этого конца
        private int AddEnd(Path path, Vector3Int point, Vector3Int next, PipeEnd end, Host host, bool isHidden) {
            PipeAxis axis = GetAxis(point, next);
            Mark(path, point);
            switch (end) {
                case PipeEnd.Ceiling when axis == PipeAxis.Deep:
                    AddPart(path, point, PipePart.WallHole, PipeRank.Hole);
                    AddPart(path, point, next.y > point.y ? PipePart.CapBottom : PipePart.CapTop, PipeRank.Elbow);
                    return 0;
                case PipeEnd.Ceiling:
                    AddPart(path, point, PipePart.CeilingHole, PipeRank.Joint);
                    return 0;
                case PipeEnd.Floor when axis == PipeAxis.Deep:
                    // Труба пришла со стороны зрителя: за ней видна дальняя дуга кольца
                    AddPart(path, point, PipePart.FloorHoleFar, PipeRank.Hole);
                    return 0;
                case PipeEnd.Floor:
                    AddPart(path, point, PipePart.FloorHole, PipeRank.Joint);
                    return 0;
                case PipeEnd.Wall:
                    AddLastHole(path, axis, point, next);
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

            if (host == null && axis != PipeAxis.Up && IsInsideWall(point)) {
                // Кончилась внутри стены: в комнате её начало закрывает гильза
                AddLastHole(path, axis, LeaveWall(point, next), next);
                return 0;
            }

            if (host == null) {
                bool isPlug = (PipeSheet.HasSockets(path.Look) || path.Look == PipeLook.Tray) && axis == PipeAxis.Across;
                AddPart(path, point, isPlug ? next.x > point.x ? PipePart.PlugLeft : PipePart.PlugRight : PipeSheet.GetPart(PipePart.Joint, axis), PipeRank.Joint);
                return 0;
            }

            Mark(host.Path, host.Point);
            if (axis == PipeAxis.Across && (host.Path.StartHost?.Path == path || host.Path.EndHost?.Path == path)) {
                // Тройник в этом месте уже нарисовал отвод, осталось закрыть его торец
                const int teeEnd = 7;
                AddPart(path, point + GetStep(next, point) * teeEnd, PipePart.Joint, PipeRank.Joint);
                return 0;
            }

            if (host.IsReached && axis == PipeAxis.Across && Enumerable.Range(1, host.Path.Points.Count - 1).Any(i => (host.Path.Points[i - 1] == host.Point || host.Path.Points[i] == host.Point) && GetAxis(host.Path.Points[i - 1], host.Path.Points[i]) == PipeAxis.Across)) {
                // Дотянулся до поворота с другой стороны: труба идёт насквозь, а вверх уходит отвод
                AddPart(host.Path, host.Point, PipeSheet.GetPart(PipePart.Tee, PipeAxis.Across), PipeRank.Tee);
                return 0;
            }

            if (axis == host.Axis) {
                // Переход на другую толщину закрывает муфта по толстой трубе
                AddPart(host.Path.Radius > path.Radius ? host.Path : path, point, PipeSheet.GetPart(PipePart.Joint, axis), PipeRank.Joint);
                return 0;
            }

            if (axis == PipeAxis.Deep && next.y > point.y && IsWall(next) && GetLength(point, next) < Size) {
                // Отвод сразу уходит в стену за магистралью, его не видно
                return GetLength(point, next);
            }

            if (host.Path.Look == PipeLook.Tray && host.Axis == PipeAxis.Across && PipeSheet.IsCable(path.Look)) {
                // Кабели лежат у верхнего края лотка, отвод сходит с них дугой
                const int cables = 4;
                int bend = PipeSheet.GetBend(path.Look), middle = host.Path.Points.Sum(p => p.x) / host.Path.Points.Count;
                bool isUp = GetScreen(next) > GetScreen(point);
                AddPart(path, point + Vector3Int.forward * cables, (axis == PipeAxis.Up ? PipePart.ElbowUp : PipePart.ElbowDeep) + (middle >= point.x ? 0 : 1) + (isUp ? 0 : 2), PipeRank.Elbow);
                return isUp ? bend + cables : bend - cables;
            }

            // Отвод начинается от стенки толстой трубы
            const int socketShift = 4, teeHalf = 8;
            int cut = axis != PipeAxis.Across && host.Axis != PipeAxis.Across ? teeHalf : host.Path.Radius - 1;
            // Кабели соединяют в коробке, а не тройником
            AddPart(host.Path, host.Point, PipeSheet.IsCable(path.Look) && host.Path.Look != PipeLook.Tray ? PipePart.Box : PipeSheet.GetPart(PipePart.Tee, host.Axis), PipeRank.Tee);
            // Стояк у пола закрывает свой отвод, а срезанный остался бы с раструбом поверх среза
            if (isHidden || _isCutWithWall && axis == PipeAxis.Deep && host.Axis == PipeAxis.Up && next.y > point.y) {
                return cut;
            }

            AddPart(path, point + GetStep(point, next) * (cut + (PipeSheet.HasSockets(path.Look) ? socketShift : 1)), PipeSheet.GetPart(PipePart.Joint, axis), PipeRank.Joint);
            return cut;
        }

        // Кран на отводе, пока он не ушёл в потолок, и задвижка у оборудования
        private void AddTaps(Path path) {
            const int fromJoint = 24, fromPair = 37, fromMain = 34, tapLength = 48, shortLength = 36, fromDevice = 26, gateLength = 52;
            bool isWater = path.Look is >= PipeLook.SupplyThin and <= PipeLook.HotThin or PipeLook.SupplyMiddle or PipeLook.ReturnMiddle;
            if (isWater && (path.StartHost ?? path.EndHost) != null && path.Look is not (PipeLook.Cold or PipeLook.Hot)) {
                List<Vector3Int> points = path.StartHost != null ? path.Points : Enumerable.Reverse(path.Points).ToList();
                List<(PipeAxis Axis, Vector3Int Place)> places = GetTapPlaces(points);
                // Запас до чужой трубы сначала полный, в тесноте меньше. Совсем без просвета кран не рисуется
                foreach (int gap in new[] { 8, 3 }) {
                    int free = places.FindIndex(p => IsTapFree(path, p.Axis, p.Place, gap) && !_taps.Any(t => t.Overlaps(GetTapArea(p.Axis, p.Place))));
                    if (free >= 0) {
                        AddTap(places[free].Axis, places[free].Place);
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

            // Сначала обычное место крана и вся его прямая, ближние точки раньше, потом соседние прямые того же отвода
            List<(PipeAxis, Vector3Int)> GetTapPlaces(List<Vector3Int> points) {
                const int nearest = 18, last = 16, body = 14;
                List<(PipeAxis, Vector3Int)> places = new();
                for (int i = 1; i < Mathf.Min(points.Count, places.Count > 0 ? 5 : 3); i++) {
                    PipeAxis axis = GetAxis(points[i - 1], points[i]);
                    int length = GetLength(points[i - 1], points[i]);
                    if (IsHidden(points, i - 1) && i + 1 < points.Count) {
                        // Кран ставят там, где до него дотянуться: на открытом куске перед магистралью
                        Vector3Int open = points[i] + Vector3Int.down * (length + fromMain);
                        for (; open.y > points[i + 1].y + fromJoint && !IsWall(open); open += Vector3Int.down) {
                            places.Add((PipeAxis.Deep, open));
                        }

                        break;
                    }

                    Vector3Int from = points[i - 1], step = GetStep(from, points[i]);
                    int shift = axis == PipeAxis.Deep ? fromMain : axis == PipeAxis.Up ? fromPair : fromJoint;
                    bool isFit = length >= (places.Count > 0 ? shortLength : tapLength) && (places.Count > 0 || !IsWall(from + step * shift));
                    if (isFit && (axis != PipeAxis.Deep || i == 1 && points[1].y < points[0].y)) {
                        places.AddRange(Enumerable.Range(nearest, Mathf.Max(1, length - last - nearest + 1)).OrderBy(s => Mathf.Abs(s - shift)).Select(s => (axis, from + step * s)).Where(p => !IsWall(p.Item2) && (axis != PipeAxis.Across || !IsWall(p.Item2 + step * body) && !IsWall(p.Item2 - step * body))));
                    }
                }

                return places;
            }

            void AddTap(PipeAxis axis, Vector3Int place) {
                RectInt source = axis == PipeAxis.Across ? PipeSheet.LevelTap : PipeSheet.UprightTap;
                Add(source, ToScreen(place) - new Vector2Int(source.width, source.height) / 2, place, PipeRank.Tap);
                Mark(path, place);
                _taps.Add(GetTapArea(axis, place));
            }

            // Корпус с ручкой: краны соседних труб стоят вразбежку, а не друг на друге
            RectInt GetTapArea(PipeAxis axis, Vector3Int place) => axis == PipeAxis.Across ? new RectInt(ToScreen(place) - new Vector2Int(8, 6), new Vector2Int(16, 18)) : new RectInt(ToScreen(place) - new Vector2Int(8, 12), new Vector2Int(16, 18));
        }

        private void AddRun(Run run) {
            PipeLook look = run.Path.Look;
            switch (run.Axis) {
                case PipeAxis.Across: {
                    for (int x = run.Low.x; x < run.High.x;) {
                        if (IsAlongWall(x)) {
                            // Идёт внутри стены
                            x = GetCell(x) * Size + Half;
                            continue;
                        }

                        int from = GetRemainder(x, PipeSheet.LongStrip), next = Mathf.Min(run.High.x, x + PipeSheet.LongStrip - from);
                        for (int border = GetCell(x) * Size + Half; border < next; border += Size) {
                            next = IsAlongWall(border) ? border : next;
                        }

                        Vector3Int place = new(x, run.Low.y, run.Low.z);
                        PipeGroup group = GetGroup(place);
                        // Кусок не длиннее своей сетки
                        for (int cell = GetCell(x) + 1; cell * Size - Half < next; cell++) {
                            if (!GetGroup(new Vector3Int(cell * Size, place.y, place.z)).Equals(group)) {
                                next = cell * Size - Half;
                            }
                        }

                        Add(PipeSheet.GetStrip(look, run.Axis, from, next - x), ToScreen(place) - new Vector2Int(0, PipeSheet.Cell / 2), GetLayer(run.Path, place), PipeRank.Run);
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
                    // Верх заходит на нижнюю часть и закрывает кольцо среза
                    AddUpright(look, run.Axis, above, run.Low.y + Mathf.Max(run.Low.z, cut - (_isCutWithWall ? run.Path.Radius : 0)), run.Low.y + run.High.z);
                    if (_isCutWithWall && run.Low.z < cut && cut < run.High.z) {
                        AddPart(run.Path, new Vector3Int(run.Low.x, run.Low.y, cut), PipePart.CutTop, PipeRank.Clamp);
                    }

                    break;
            }

            AddRunJoints(run);

            bool IsAlongWall(int x) {
                Vector3Int cell = new(GetCell(x) * Size, run.Low.y, 0);
                return IsWall(cell) && (IsWall(cell + Vector3Int.right * Size) || IsWall(cell + Vector3Int.left * Size));
            }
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

        // Хомут, который выглядывает из-за лежачей трубы впереди, читается фланцем на ней
        private bool IsHalfCovered(Vector3Int place, Path path) {
            const int clear = 8;
            return _runs.Any(r => r.Path != path && r.Axis == PipeAxis.Across && r.Low.y <= place.y && r.Low.x < place.x && r.High.x > place.x && Mathf.Abs(r.Low.y + r.Low.z - place.y - place.z) < r.Path.Radius + clear);
        }

        private void AddSupports() {
            const int None = int.MaxValue;
            // На стене хомуты соседних труб сидят на общей стойке
            foreach (var column in _runs.Where(r => r.Axis == PipeAxis.Across && IsOnWall(r)).SelectMany(r => GetPlaces(r, SupportStep, SupportStep / 2).Where(p => FindWall(p) != null).Select(p => (Place: p, r.Path)))
                         .GroupBy(s => (s.Place.x, FindWall(s.Place)))) {
                const int maxGap = 52, railOut = 5;
                List<(Vector3Int Place, Path Path)> supports = column.OrderBy(s => s.Place.z).ToList();
                for (int i = 0; i < supports.Count;) {
                    int end = i + 1;
                    while (end < supports.Count && supports[end].Place.z - supports[end - 1].Place.z <= maxGap) {
                        end++;
                    }

                    List<(Vector3Int Place, Path Path)> cluster = supports.GetRange(i, end - i);
                    int shift = FindShift(cluster.Select(s => (s.Place, _runs.First(r => r.Path == s.Path && r.Axis == PipeAxis.Across && r.Low.y == s.Place.y && r.Low.z == s.Place.z && r.Low.x <= s.Place.x && r.High.x >= s.Place.x))).ToList(), true);
                    if (shift != None) {
                        cluster = cluster.Select(s => (s.Place + Vector3Int.right * shift, s.Path)).ToList();
                    }

                    cluster.ForEach(s => AddPart(s.Path, s.Place, PipePart.Clamp, PipeRank.Clamp));
                    if (cluster.Count > 1) {
                        Vector3Int back = cluster.Select(s => GetLayer(s.Path, s.Place)).OrderByDescending(p => p.y).First();
                        int low = cluster[0].Place.y + cluster[0].Place.z - cluster[0].Path.Radius - railOut, high = cluster[^1].Place.y + cluster[^1].Place.z + cluster[^1].Path.Radius + railOut;
                        Add(Cut(PipeSheet.Rail, high - low), new Vector2Int(back.x - PipeSheet.Rail.width / 2, low), back, PipeRank.Support);
                    }

                    i = end;
                }
            }

            List<(Vector3Int Place, int Radius)> shelves = new(), hangers = new();
            List<(Vector3Int Place, Run Run)> hanging = new();
            foreach (Run run in _runs) {
                bool isHanging = run.Low.z > LowHeight;
                if (run.Axis == PipeAxis.Up && (IsOnWall(run) || IsWall(run.Low + Vector3Int.right * Size) || IsWall(run.Low + Vector3Int.left * Size))) {
                    foreach (Vector3Int place in GetPlaces(run, UprightStep, 0).Where(p => !IsHalfCovered(p, run.Path))) {
                        AddPart(run.Path, place, PipeSheet.GetPart(PipePart.Clamp, run.Axis), PipeRank.Clamp);
                    }
                } else if (run.Axis == PipeAxis.Across && !IsOnWall(run) && isHanging) {
                    foreach (Vector3Int free in GetPlaces(run, SupportStep, SupportStep / 2)) {
                        hanging.Add((free, run));
                    }
                } else if (run.Axis == PipeAxis.Deep && isHanging) {
                    // Полка за трубой, кран или раструб ей не мешает
                    foreach (Vector3Int place in GetPlaces(run, HangerStep, HangerStep / 2, false)) {
                        shelves.Add((place, run.Path.Radius));
                    }
                }
            }

            // Тяга не надевается на чужую отвесную трубу, а встаёт рядом. Соседние трубы сдвигают вместе: тяга у них общая
            foreach (var column in hanging.GroupBy(h => h.Place.x)) {
                int common = FindShift(column.ToList());
                foreach ((Vector3Int free, Run run) in column) {
                    int shift = common != None ? common : FindShift(new List<(Vector3Int, Run)> { (free, run) });
                    if (shift == None) {
                        continue;
                    }

                    Vector3Int place = free + Vector3Int.right * shift;
                    AddPart(run.Path, place, PipePart.Clamp, PipeRank.Clamp);
                    hangers.Add((place, run.Path.Radius));
                }
            }

            int FindShift(List<(Vector3Int Place, Run Run)> column, bool isOnWall = false) {
                foreach (int shift in new[] { 0, 14, -14, 22, -22, 30, -30, 38, -38, 46, -46 }) {
                    if (column.All(h => IsFree(h.Run, h.Place + Vector3Int.right * shift, isOnWall))) {
                        return shift;
                    }
                }

                return None;
            }

            bool IsFree(Run own, Vector3Int place, bool isOnWall) => place.x - own.Low.x >= Clearance && own.High.x - place.x >= Clearance && !IsWall(place) && _fittings[own.Path].All(f => (f - place).sqrMagnitude >= Clearance * Clearance)
                                                      && !_runs.Any(r => r.Axis != PipeAxis.Across && r.Path.Look != PipeLook.Tray && IsAtRod(r, place, isOnWall ? Clearance : place.y + Ceiling - GetScreen(place)))
                                                      && (isOnWall || !_taps.Any(t => t.xMin < place.x + 5 && t.xMax > place.x - 5 && t.yMin < place.y + Ceiling && t.yMax > GetScreen(place)));

            static bool IsAtRod(Run run, Vector3Int place, int height) => Mathf.Abs(run.Low.x - place.x) < run.Path.Radius + 7 && GetScreen(run.Low) < GetScreen(place) + height && GetScreen(run.High) > GetScreen(place) - Clearance;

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
                    // У боковой стены полка заделана в неё, а тяга там не нужна
                    if (IsWall(new Vector3Int(left, row.Key, 0))) {
                        left = GetCell(left) * Size + Half;
                    } else {
                        AddRod(back, left + 1, low, row.Key);
                    }

                    if (IsWall(new Vector3Int(right, row.Key, 0))) {
                        right = GetCell(right) * Size - Half;
                    } else {
                        AddRod(back, right - 3, low, row.Key);
                    }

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
                // Снаружи дома грунт, гильзу там не видно
                Vector3Int open = isWallAfter ? border - step : border + step;
                if (isWallAfter != isWallBefore && _plan.IsFloor(new Vector2Int(GetCell(open.x), GetCell(open.y)))) {
                    AddHole(path, axis, border, isWallAfter ? step : -step);
                }
            }
        }

        // direction — в какую сторону от точки стена
        private void AddHole(Path path, PipeAxis axis, Vector3Int point, Vector3Int direction) {
            Mark(path, point);
            if (axis == PipeAxis.Across) {
                AddPart(path, point, direction.x > 0 ? PipePart.SideHoleRight : PipePart.SideHoleLeft, PipeRank.Joint);
            } else if (axis == PipeAxis.Deep && direction.y > 0 && !_paths.Any(p => p != path && (CoversHole(p, point) || HasSleeve(p, point)))) {
                // С дальней стороны стены гильзы не видно
                AddPart(path, point, PipePart.WallHole, PipeRank.Hole);
            }
        }

        // Труба кончилась в стене: открытого среза не остаётся ни с какой стороны
        private void AddLastHole(Path path, PipeAxis axis, Vector3Int point, Vector3Int next) {
            bool isNear = axis == PipeAxis.Deep ? next.y > point.y : axis == PipeAxis.Up;
            if (isNear) {
                Mark(path, point);
                AddPiece(path, point, PipePart.FrontHole, PipeRank.Joint);
            } else {
                AddHole(path, axis, point, GetStep(next, point));
            }
        }

        // Кольцо этой трубы уже стоит выше, над тройником
        private static bool HasSleeve(Path path, Vector3Int hole) => path.IsAtSleeve && path.Points[0].x == hole.x && hole.y - path.Points[0].y is >= 0 and <= Half && hole.z <= path.Points[0].z && hole.z >= path.Points[^1].z;

        // Магистраль на стене прямо перед гильзой
        private static bool CoversHole(Path path, Vector3Int hole) {
            for (int i = 1; i < path.Points.Count; i++) {
                Vector3Int from = path.Points[i - 1], to = path.Points[i];
                bool isBefore = GetAxis(from, to) == PipeAxis.Across && hole.x > Mathf.Min(from.x, to.x) && hole.x < Mathf.Max(from.x, to.x) && hole.y - from.y is > 0 and < Half;
                if (isBefore && Mathf.Abs(hole.y + hole.z - from.y - from.z) <= path.Radius) {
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
                Vector3Int layer = run.Axis == PipeAxis.Across ? GetLayer(run.Path, run.Low) : run.Low;
                RectInt area = run.Axis == PipeAxis.Across ? Between(new Vector2Int(low.x, low.y - radius - down), new Vector2Int(high.x, high.y)) : Between(new Vector2Int(low.x, low.y - 1), new Vector2Int(low.x + radius + right, high.y));
                area.yMin = Mathf.Max(area.yMin, foot);
                int cut = run.Axis == PipeAxis.Up ? Mathf.Clamp(run.Low.y + CutHeight, area.yMin, area.yMax) : area.yMin;
                if (cut > area.yMin) {
                    AddShadow(layer, new RectInt(area.x, area.y, area.width, cut - area.yMin), false);
                }

                if (area.yMax > cut) {
                    AddShadow(new Vector3Int(layer.x, layer.y, run.Axis == PipeAxis.Up ? CutHeight + 1 : layer.z), new RectInt(area.x, cut, area.width, area.yMax - cut), false);
                }
            } else if (run.Axis != PipeAxis.Up && !IsWall((run.Low + run.High) / 2)) {
                // Короткий отвод дал бы пятнышко, а труба под потолком — полосу далеко от себя: на полу это мусор
                if (run.Length < Size || run.Low.z > LowHeight) {
                    return;
                }

                Vector2Int side = run.Axis == PipeAxis.Across ? new Vector2Int(0, radius) : new Vector2Int(radius, 0), shift = new(run.Axis == PipeAxis.Deep ? right : 0, run.Low.z - lowDown);
                AddShadow(run.Low, Between(new Vector2Int(run.Low.x, run.Low.y) - side + shift, new Vector2Int(run.High.x, run.High.y) + side + shift), true);
            }
        }

        private void AddShadow(Vector3Int place, RectInt area, bool isOnFloor) {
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

                if (!_shadows.TryGetValue(group, out (int Depth, List<RectInt> Rects) found)) {
                    _shadows[group] = found = (GetDepth(at), new List<RectInt>());
                }

                found.Rects.Add(new RectInt(x, area.y, next - x, area.height));
                x = next;
            }
        }

        // Тени соседних труб сливаются, а не темнеют на пересечении
        private void AddShadows() {
            RectInt source = PipeSheet.Shadow;
            foreach ((PipeGroup group, (int depth, List<RectInt> rects)) in _shadows) {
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
            if (!IsInsideWall(place)) {
                AddPiece(path, place, part, rank);
            }
        }

        private void AddPiece(Path path, Vector3Int place, PipePart part, PipeRank rank) {
            RectInt source = PipeSheet.GetPart(path.Look, part);
            Vector2Int target = ToScreen(place) - Vector2Int.one * (PipeSheet.Cell / 2);
            if ((part is PipePart.FloorHole or PipePart.FloorHoleFar or PipePart.FrontHole)) {
                // Фланец у боковой стены уходит под неё, а не торчит на её срезе
                int cell = GetCell(place.x), row = GetCell(place.y) + (IsWall(place) ? 1 : 0);
                int left = IsWall(new Vector2Int(cell - 1, row)) ? Mathf.Max(0, cell * Size - Half - target.x) : 0, right = IsWall(new Vector2Int(cell + 1, row)) ? Mathf.Max(0, target.x + source.width - cell * Size - Half) : 0;
                source = new RectInt(source.x + left, source.y, source.width - left - right, source.height);
                target.x += left;
            }

            Add(source, target, GetLayer(path, place), rank);
            _parts.Add((_pieces[^1], path, place));
        }

        // Раструб шире трубы: если его закрывает такая же труба впереди, по бокам торчат только обрывки контура
        private void RemoveCovered() {
            const int near = 2, length = 10;
            HashSet<PipePiece> covered = new();
            foreach ((PipePiece piece, Path path, Vector3Int place) in _parts) {
                // Концы и повороты остаются: без них виден голый срез
                if (piece.Rank is not (PipeRank.Joint or PipeRank.Clamp) || path.Points[0] == place && path.Start != PipeEnd.Joint || path.Points[^1] == place && path.End != PipeEnd.Joint) {
                    continue;
                }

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

        // Лотки и кабели вдоль стены висят на одной глубине с магистралями. Они на слой дальше: отвод из потолка проходит
        // перед ними весь, вместе с краном и тенью, а не одним краном
        private Vector3Int GetLayer(Path path, Vector3Int place) => PipeSheet.IsCable(path.Look) && !_isCutWithWall && FindWall(place) != null ? place + Vector3Int.up + Vector3Int.back : place;

        private void Add(RectInt source, Vector2Int target, Vector3Int place, PipeRank rank) {
            _pieces.Add(new PipePiece { Source = source, Target = target, Depth = GetDepth(place), Rank = rank, Group = GetGroup(place) });
        }

        private void Mark(Path path, Vector3Int place) => _fittings[path].Add(place);

        // Поселенец у самой стены стоит перед трубой второго ряда
        private int GetDepth(Vector3Int place) {
            const int nearest = 29, cabinet = 48;
            foreach (Vector3Int entry in _cabinets) {
                if (Mathf.Abs(place.x - entry.x) < Half && place.y <= entry.y && place.y > entry.y - cabinet) {
                    return entry.y - cabinet;
                }
            }

            // В квартире труба сразу за всем, что стоит у стены и висит на ней, но перед обоями: обои ниже стены на 0.1 клетки,
            // а кухня сортируется по своей середине, на 0.17 ниже
            const int behindFurniture = 4;
            if (IsWall(place)) {
                // Боковая стена у дальней рисуется высокой, и труба, которая идёт сквозь неё, пряталась бы за ней вместе с гильзой
                return Mathf.Min(place.y, GetCell(place.y) * Size - 1);
            }

            return FindWall(place) is not { } wall ? place.y : _isCutWithWall ? wall * Size - behindFurniture : Mathf.Max(place.y, wall * Size - nearest);
        }

        // Ряд стены, к которой прижата труба
        private int? FindWall(Vector3Int place) {
            Vector2Int cell = new(GetCell(place.x), GetCell(place.y - 1));
            return place.y >= cell.y * Size && IsWall(cell + Vector2Int.up) && !IsWall(cell) ? cell.y + 1 : null;
        }

        // Начало трубы бывает внутри боковой стены, поэтому смотрим на середину
        private bool IsOnWall(Run run) => FindWall((run.Low + run.High) / 2) != null;

        // Стояк, перемычка и колено до длинной трубы или врезки
        private void FindBends() {
            const int longest = Size * 7 / 2, half = 12;
            foreach (Path path in _paths.Where(p => p.Start == PipeEnd.Ceiling && !PipeSheet.IsCable(p.Look))) {
                List<Vector3Int> points = path.Points.Take(1).ToList();
                for (int i = 1; i < path.Points.Count && (GetAxis(points[^1], path.Points[i]) != PipeAxis.Deep || GetLength(points[^1], path.Points[i]) < Size); i++) {
                    points.Add(path.Points[i]);
                }

                Vector3Int low = points.Aggregate(Vector3Int.Min), high = points.Aggregate(Vector3Int.Max);
                if (low.x == high.x || high.x - low.x > longest || low.z <= CutHeight) {
                    continue;
                }

                int left = GetCell(low.x), right = GetCell(high.x);
                List<(int Wall, RoomPlan Behind)> walls = new();
                for (int x = left; x <= right; x++) {
                    Vector2Int cell = new(x, GetCell(low.y - 1));
                    if (!IsWall(cell) && FindCovered(cell) is { Wall: { } wall, Behind: { } behind } && !IsPartition(x, wall)) {
                        walls.Add((wall, behind));
                    }
                }

                if (walls.Count > 0) {
                    (int nearest, RoomPlan room) = walls.OrderBy(w => w.Wall).First();
                    _bends.Add((low - Vector3Int.one * half, high + Vector3Int.one * half, new PipeGroup(Mathf.FloorToInt(left / (float)GroupLength), 0, nearest, room, false, (left, right - left + 1))));
                }
            }
        }

        private PipeGroup GetGroup(Vector3Int place) {
            foreach ((Vector3Int low, Vector3Int high, PipeGroup bend) in _bends) {
                if (Vector3Int.Max(low, place) == place && Vector3Int.Min(high, place) == place) {
                    return new PipeGroup(bend.From, GetDepth(place), bend.Wall, bend.Behind, false, bend.Span);
                }
            }

            // Труба на высоте закрывает комнату за ближайшей стеной и должна гаснуть вместе с этой стеной
            Vector2Int cell = new(GetCell(place.x), GetCell(place.y - 1));
            if (!_groups.TryGetValue(cell, out PipeGroup group)) {
                (int? wall, RoomPlan behind) = FindCovered(cell);
                // У перегородки за стеной снова стена, комнаты там нет. Труба гаснет вместе с соседними кусками, а не сама по себе
                if (!_isCutWithWall && (IsWall(cell) || wall is { } end && IsPartition(cell.x, end))) {
                    List<Vector2Int> sides = new[] { cell + Vector2Int.left, cell + Vector2Int.right }.Where(c => !IsWall(c)).ToList();
                    if (sides.Count > 0) {
                        (wall, behind) = sides.Select(FindCovered).OrderBy(s => s.Behind == null).First();
                    }
                }

                // Стояк в квартире срезан и там, где за стеной улица
                _groups[cell] = group = new PipeGroup(Mathf.FloorToInt(cell.x / (float)GroupLength), 0, behind == null && !_isCutWithWall ? null : wall, behind);
            }

            return place.z <= CutHeight ? new PipeGroup(group.From, GetDepth(place), null, null) : new PipeGroup(group.From, GetDepth(place), group.Wall, group.Behind);
        }

        // Стена здесь уходит вглубь или это её торец
        private bool IsPartition(int x, int y) => IsWall(new Vector2Int(x, y + 1)) || !IsWall(new Vector2Int(x - 1, y)) && !IsWall(new Vector2Int(x + 1, y));

        // Ближайшая стена за этой клеткой и комната за ней: их закрывает висящая труба
        private (int? Wall, RoomPlan Behind) FindCovered(Vector2Int cell) {
            for (int y = cell.y + 1; y < cell.y + Storeys.Height; y++) {
                if (IsWall(new Vector2Int(cell.x, y))) {
                    return (y, Enumerable.Range(1, Storeys.Height).Select(i => _plan.GetRoom(new Vector2Int(cell.x, y + i))).FirstOrDefault(r => r != null));
                }
            }

            return (null, null);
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
