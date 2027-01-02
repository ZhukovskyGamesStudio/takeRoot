using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Режет город на кварталы, улицы и перекрёстки. Куски не перекрываются, а между ними остаются только вода, рельсы и поле
    public class CityPieces {
        // За тротуаром ещё полтора метра улицы: там стоят фонари и столбы
        public const int BehindWalk = 3;
        private const int Tiles = CityCells.TilesPerMeter;

        // Дальше края самой широкой улицы от середины перекрёстка
        private const float Corner = 14f;

        // Клетки вокруг дома, которые всегда остаются его кварталу
        private const int ToWall = 2;

        // Полоса ничьей земли у края квартала: клетки города крупные, и край у них ступеньками. Обрезки застройки, слишком мелкие для своего квартала, достаются соседу целиком
        private const int Seam = 4;

        private readonly CityPlan _plan;
        private readonly short[] _land;
        private readonly Dictionary<int, CityPiece> _byNumber = new();

        // Хвосты улиц, которые чуть проскочили перекрёсток, и перемычки внутри него
        private readonly List<(List<Vector2> points, float half, CityPiece crossroad)> _stubs = new();

        public IReadOnlyList<CityPiece> Blocks { get; }
        public IReadOnlyList<CityPiece> Streets { get; }
        public IReadOnlyList<CityPiece> Crossroads { get; }

        public CityPieces(CityPlan plan) {
            _plan = plan;
            _land = SpreadLand();
            Blocks = CutBlocks();
            (Streets, Crossroads) = CutStreets();
            foreach (CityPiece piece in Blocks.Concat(Streets).Concat(Crossroads)) {
                _byNumber[piece.Number] = piece;
            }

            LinkBlocks();
        }

        public CityPiece Get(int number) => _byNumber.GetValueOrDefault(number);

        // Всё, что загружается вместе с этими кварталами. Общие улицы соседей берутся один раз
        public List<CityPiece> GetAround(IEnumerable<CityPiece> blocks) {
            List<CityPiece> chosen = blocks.ToList();
            return chosen.Concat(chosen.SelectMany(b => b.Crossroads)).Concat(chosen.SelectMany(b => b.Streets)).Distinct().OrderByDescending(p => p.Kind).ThenBy(p => p.Number).ToList();
        }

        // Ближайшая к месту города улица из подходящих
        public CityPiece FindStreet(Vector2 place, System.Func<CityPiece, bool> isSuitable) => Streets.Where(isSuitable).OrderBy(s => CityCurve.GetNearest(s.Points, place * Tiles).distance).FirstOrDefault();

        // От оси до края куска
        public static float GetHalf(CityStreet street) => StreetProfile.Create(street).Reach + BehindWalk;

        // Чья каждая клетка прямоугольника. Ноль — ничья
        public int[] Draw(RectInt window) {
            int[] owners = new int[window.width * window.height];
            float[] depths = new float[owners.Length];
            foreach (CityPiece street in Streets.Where(s => s.Bounds.Overlaps(window))) {
                DrawLine(street.Points, GetHalf(street.Street), street.Number);
            }

            foreach ((List<Vector2> points, float half, CityPiece crossroad) in _stubs) {
                DrawLine(points, half, crossroad.Number);
            }

            // Круг перекрёстка забирает середину у всех, кто к нему подходит
            float[] near = new float[owners.Length];
            foreach (CityPiece crossroad in Crossroads.Where(c => c.Bounds.Overlaps(window))) {
                HashSet<int> arms = crossroad.Streets.Select(s => s.Number).Append(crossroad.Number).ToHashSet();
                foreach (Vector2 node in crossroad.Nodes) {
                    ForEach(new RectInt(Vector2Int.FloorToInt(node - Vector2.one * crossroad.Radius), Vector2Int.one * (2 * Mathf.CeilToInt(crossroad.Radius) + 2)), (cell, i) => {
                        float inside = crossroad.Radius - (cell - node).magnitude;
                        if (inside > near[i] && depths[i] > 0f && (owners[i] >= CityPiece.GetNumber(PieceKind.Crossroad, 0) || arms.Contains(owners[i]))) {
                            (near[i], owners[i]) = (inside, crossroad.Number);
                        }
                    });
                }
            }

            ForEach(window, (cell, i) => {
                if (owners[i] == 0 && GetLand(cell) is var block and > 0) {
                    owners[i] = CityPiece.GetNumber(PieceKind.Block, block);
                }
            });
            // На косой улице угол дома бывает у самого тротуара: его земля всё равно в квартале
            foreach (CityPiece block in Blocks.Where(b => b.Bounds.Overlaps(window))) {
                foreach (CityBuilding house in block.Block.Buildings) {
                    ForEach(new RectInt(house.Area.position * Tiles - Vector2Int.one * ToWall, house.Area.size * Tiles + 2 * ToWall * Vector2Int.one), (_, i) => owners[i] = block.Number);
                }
            }

            return owners;

            void DrawLine(List<Vector2> points, float half, int number) {
                for (int j = 1; j < points.Count; j++) {
                    Vector2 from = points[j - 1], along = points[j] - from;
                    Vector2Int min = Vector2Int.FloorToInt(Vector2.Min(from, points[j]) - Vector2.one * half), max = Vector2Int.CeilToInt(Vector2.Max(from, points[j]) + Vector2.one * half);
                    ForEach(new RectInt(min, max - min + Vector2Int.one), (cell, i) => {
                        float part = Mathf.Clamp01(Vector2.Dot(cell - from, along) / Mathf.Max(along.sqrMagnitude, 0.01f)), depth = half - (from + along * part - cell).magnitude;
                        if (depth > depths[i]) {
                            (depths[i], owners[i]) = (depth, number);
                        }
                    });
                }
            }

            void ForEach(RectInt area, System.Action<Vector2Int, int> act) {
                int right = Mathf.Min(area.xMax, window.xMax), top = Mathf.Min(area.yMax, window.yMax);
                for (int y = Mathf.Max(area.yMin, window.yMin); y < top; y++) {
                    for (int x = Mathf.Max(area.xMin, window.xMin); x < right; x++) {
                        act(new Vector2Int(x, y), (y - window.yMin) * window.width + x - window.xMin);
                    }
                }
            }
        }

        private int GetLand(Vector2Int cell) {
            Vector2 point = ((Vector2)cell + Vector2.one / 2f) / Tiles;
            return _plan.Ground.Contains(point) ? _land[_plan.Ground.GetIndex(point)] : 0;
        }

        private short[] SpreadLand() {
            int width = _plan.Ground.Width;
            short[] land = (short[])_plan.BlockMap.Ids.Clone();
            List<int> front = Enumerable.Range(0, land.Length).Where(c => land[c] > 0).ToList();
            for (int step = 0; front.Count > 0; step++) {
                List<int> next = new();
                foreach (int cell in front) {
                    foreach (int beside in new[] { cell - 1, cell + 1, cell - width, cell + width }) {
                        Vector2 center = CityBlockMap.GetCenter(beside, width);
                        if (beside >= 0 && beside < land.Length && land[beside] == 0 && !_plan.Ground.Has(center, GroundFlags.Water | GroundFlags.Track) && (step < Seam || _plan.Ground.GetBlock(center) != BlockKind.Field)) {
                            land[beside] = land[cell];
                            next.Add(beside);
                        }
                    }
                }

                front = next;
            }

            return land;
        }

        private List<CityPiece> CutBlocks() {
            const int size = CityGround.CellSize * Tiles;
            Dictionary<int, CityPiece> blocks = _plan.Blocks.ToDictionary(b => b.Id, b => new CityPiece { Kind = PieceKind.Block, Number = CityPiece.GetNumber(PieceKind.Block, b.Id), Block = b });
            for (int i = 0; i < _land.Length; i++) {
                if (_land[i] > 0) {
                    CityPiece block = blocks[_land[i]];
                    block.Bounds = Join(block.Bounds, new RectInt(i % _plan.Ground.Width * size, i / _plan.Ground.Width * size, size, size));
                }
            }

            return blocks.Values.Where(b => b.Bounds.width > 0).OrderBy(b => b.Number).ToList();
        }

        private (List<CityPiece>, List<CityPiece>) CutStreets() {
            CityStreetGraph graph = new(_plan, false);
            List<CityPiece> crossroads = new();
            CityPiece[] atNode = new CityPiece[graph.Nodes.Count];
            for (int node = 0; node < graph.Nodes.Count; node++) {
                List<CityStreet> met = graph.Links[node].Select(e => graph.Edges[e].Street).ToList();
                // Две разные улицы сошлись концами: это угол, и он тоже перекрёсток
                if (met.Count > 2 || met.Count == 2 && met[0] != met[1]) {
                    atNode[node] = new CityPiece { Kind = PieceKind.Crossroad, Radius = met.Max(GetHalf) + Corner };
                    atNode[node].Nodes.Add(graph.Nodes[node] * Tiles);
                    crossroads.Add(atNode[node]);
                }
            }

            AddJoints(graph, atNode, crossroads);
            List<(CityStreet street, List<Vector2> points, int from, int to)> ways = FindWays(graph, atNode, null);
            // Перекрёстки вплотную друг к другу становятся одним
            const float merging = 0.6f;
            foreach ((CityStreet _, List<Vector2> points, int from, int to) in ways) {
                if (atNode[from] is { } a && atNode[to] is { } b && a != b && CityCurve.GetLength(points) < (a.Radius + b.Radius) * merging) {
                    a.Nodes.AddRange(b.Nodes);
                    a.Radius = Mathf.Max(a.Radius, b.Radius);
                    crossroads.Remove(b);
                    for (int i = 0; i < atNode.Length; i++) {
                        atNode[i] = atNode[i] == b ? a : atNode[i];
                    }
                }
            }

            for (int i = 0; i < crossroads.Count; i++) {
                crossroads[i].Number = CityPiece.GetNumber(PieceKind.Crossroad, i + 1);
            }

            List<CityPiece> streets = new();
            foreach ((CityStreet street, List<Vector2> points, int from, int to) in ways) {
                CityPiece start = atNode[from], end = atNode[to];
                float length = CityCurve.GetLength(points);
                if (start != null && start == end && length < 2f * start.Radius || (start == null) != (end == null) && length < (start ?? end).Radius) {
                    _stubs.Add((points, GetHalf(street), start ?? end));
                    continue;
                }

                CityPiece piece = new() { Kind = PieceKind.Street, Number = CityPiece.GetNumber(PieceKind.Street, streets.Count + 1), Street = street, Points = points, Bounds = GetBounds(points, GetHalf(street)) };
                // Направление как у всей улицы: по нему считаются левая и правая сторона
                if (GetPlaceOnStreet(piece, 0) > GetPlaceOnStreet(piece, points.Count - 1)) {
                    points.Reverse();
                    (start, end) = (end, start);
                }

                (piece.Start, piece.End) = (start, end);
                streets.Add(piece);
                foreach (CityPiece crossroad in new[] { start, end }.Where(c => c != null).Distinct()) {
                    piece.Crossroads.Add(crossroad);
                    crossroad.Streets.Add(piece);
                }
            }

            crossroads.ForEach(c => c.Bounds = GetBounds(c.Nodes, c.Radius));
            foreach ((List<Vector2> points, float half, CityPiece crossroad) in _stubs) {
                crossroad.Bounds = Join(crossroad.Bounds, GetBounds(points, half));
            }

            return (streets, crossroads);
        }

        private static float GetPlaceOnStreet(CityPiece piece, int point) => CityCurve.GetNearest(piece.Street.Points, piece.Points[point] / Tiles).along;

        // Улица без перекрёстков тянется и за город. Где за тротуаром кончается один квартал и начинается другой или поле, она тоже делится:
        // иначе с крайним домом загружались бы километры дороги
        private void AddJoints(CityStreetGraph graph, CityPiece[] atNode, List<CityPiece> crossroads) {
            const float apart = 90f, longest = 400f, width = 2f;
            List<List<int>> passed = new();
            foreach ((CityStreet street, List<Vector2> points, int _, int _) in FindWays(graph, atNode, passed)) {
                List<int> nodes = passed[0];
                passed.RemoveAt(0);
                float length = CityCurve.GetLength(points), half = GetHalf(street), last = 0f;
                (int, int)? sides = null;
                // Последнее место, где ещё можно разрезать
                (int node, float along)? spare = null;
                for (int i = 1; i < nodes.Count; i++) {
                    float from = CityCurve.GetNearest(points, graph.Nodes[nodes[i - 1]] * Tiles).along, to = i == nodes.Count - 1 ? length : CityCurve.GetNearest(points, graph.Nodes[nodes[i]] * Tiles).along;
                    (Vector2 middle, Vector2 direction) = CityCurve.GetPoint(points, (from + to) / 2f);
                    (int, int) beside = (GetBeside(middle, direction, half, -1), GetBeside(middle, direction, half, 1));
                    sides ??= beside;
                    if (from - last >= apart && length - from >= apart) {
                        spare = (nodes[i - 1], from);
                    }

                    // У самого перекрёстка резать поздно, режем перед ним
                    bool isNeeded = beside != sides || from - last > longest;
                    if (!isNeeded || spare is not { } place || place.along < from && length - from >= apart) {
                        continue;
                    }

                    CityPiece joint = new() { Kind = PieceKind.Crossroad, Radius = half + width };
                    joint.Nodes.Add(graph.Nodes[place.node] * Tiles);
                    atNode[place.node] = joint;
                    crossroads.Add(joint);
                    (sides, last, spare) = (beside, place.along, null);
                }
            }
        }

        // Чья земля за тротуаром
        private int GetBeside(Vector2 point, Vector2 direction, float half, int side) {
            const float beyond = 3f;
            return GetLand(Vector2Int.RoundToInt(point + Vector2.Perpendicular(direction) * (side * (half + beyond))));
        }

        // Рёбра графа короткие, улица складывается из них от перекрёстка до перекрёстка
        private static List<(CityStreet street, List<Vector2> points, int from, int to)> FindWays(CityStreetGraph graph, CityPiece[] atNode, List<List<int>> passed) {
            List<(CityStreet, List<Vector2>, int, int)> ways = new();
            bool[] isUsed = new bool[graph.Edges.Count];
            // У замкнутой улицы без перекрёстков начала нет, она идёт последней
            IEnumerable<int> starts = Enumerable.Range(0, graph.Nodes.Count).OrderBy(n => atNode[n] != null || graph.Links[n].Count == 1 ? 0 : 1);
            foreach (int start in starts) {
                foreach (int first in graph.Links[start].Where(e => !isUsed[e])) {
                    List<Vector2> points = new();
                    List<int> nodes = new() { start };
                    int node = start, edge = first;
                    while (true) {
                        isUsed[edge] = true;
                        CityGraphEdge part = graph.Edges[edge];
                        points.AddRange((part.From == node ? part.Points : Enumerable.Reverse(part.Points)).Skip(points.Count > 0 ? 1 : 0).Select(p => p * Tiles));
                        node = part.GetOther(node);
                        nodes.Add(node);
                        int next = atNode[node] != null ? -1 : graph.Links[node].FindIndex(e => !isUsed[e]);
                        if (next < 0) {
                            break;
                        }

                        edge = graph.Links[node][next];
                    }

                    passed?.Add(nodes);
                    ways.Add((graph.Edges[first].Street, points, start, node));
                }
            }

            return ways;
        }

        // Улица принадлежит тем кварталам, мимо которых идёт хотя бы десяток метров
        private void LinkBlocks() {
            const float step = 4f, shortest = 20f;
            foreach (CityPiece street in Streets) {
                CityWalk walk = new(street.Points);
                Dictionary<int, int> beside = new();
                for (float along = 0f; along <= walk.Length; along += step) {
                    (Vector2 point, Vector2 direction) = walk.GetPoint(along);
                    foreach (int side in new[] { -1, 1 }) {
                        int land = GetBeside(point, direction, GetHalf(street.Street), side);
                        beside[land] = beside.GetValueOrDefault(land) + 1;
                    }
                }

                foreach (int id in beside.Where(b => b.Key > 0 && b.Value * step >= Mathf.Min(shortest, walk.Length / 2f)).Select(b => b.Key).OrderBy(i => i)) {
                    CityPiece block = _byNumber[CityPiece.GetNumber(PieceKind.Block, id)];
                    street.Blocks.Add(block);
                    block.Streets.Add(street);
                    block.Crossroads.AddRange(street.Crossroads.Where(c => !block.Crossroads.Contains(c)));
                }
            }

            foreach (CityPiece crossroad in Crossroads) {
                crossroad.Blocks.AddRange(crossroad.Streets.SelectMany(s => s.Blocks).Distinct());
            }
        }

        private static RectInt GetBounds(List<Vector2> points, float reach) {
            (Vector2 min, Vector2 max) = CityCurve.GetBounds(points);
            Vector2Int corner = Vector2Int.FloorToInt(min - Vector2.one * reach);
            return new RectInt(corner, Vector2Int.CeilToInt(max + Vector2.one * reach) - corner + Vector2Int.one);
        }

        public static RectInt Join(RectInt a, RectInt b) {
            if (a.width == 0) {
                return b;
            }

            Vector2Int min = Vector2Int.Min(a.min, b.min);
            return new RectInt(min, Vector2Int.Max(a.max, b.max) - min);
        }
    }
}
