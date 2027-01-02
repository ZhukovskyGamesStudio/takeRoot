using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace LevelGeneration {
    // Рисует изогнутые дороги по пикселям
    public class RoadPainter {
        private const int Pixels = 32, Padding = 1, Block = 4, SlotsInRow = 30;

        // У земли пиксель вдвое больше, поэтому клетке без дороги хватает картинки вчетверо меньше
        private const int WornPixels = Pixels / 2;
        private const float Pixel = 1f / Pixels;

        private static readonly Color32 Asphalt = new(80, 82, 84, 255), Marking = new(184, 194, 196, 255);
        private static readonly Color32 AsphaltFaded = new(85, 87, 88, 255), AsphaltDark = new(76, 78, 80, 255), PatchEdge = new(62, 64, 66, 255);

        // Свежая заплатка темнее дороги, старая успела выгореть
        private static readonly Color32[] Patches = { new(68, 70, 73, 255), new(73, 75, 77, 255), new(91, 92, 92, 255) };
        private static readonly Color32 Pavement = new(108, 108, 107, 255), Kerb = new(132, 131, 128, 255), KerbLight = new(150, 149, 145, 255), KerbLine = new(58, 58, 59, 255), PavementLine = new(88, 90, 80, 255), KerbFace = new(94, 93, 92, 255);
        private static readonly Color32 Rut = new(134, 123, 90, 255), RutLight = new(144, 133, 99, 255), DirtOnAsphalt = new(100, 97, 86, 255);
        private static readonly Color32[] Dirt = { new(110, 103, 72, 255), new(122, 112, 80, 255), new(101, 97, 66, 255) };

        private static readonly Color32 SlabSeam = new(98, 98, 96, 255), SlabLight = new(114, 113, 110, 255);
        private static readonly Color32 Rubber = new(136, 82, 66, 255);

        // Бордюр шириной в одиннадцать пикселей, а с той стороны, что обращена к нам, виден ещё и его бок
        private const float KerbWidth = 11f * Pixel, KerbFaceHeight = 7f * Pixel;
        private const float DashStep = 6f, DashLength = 3.2f, DashWidth = 0.18f;
        private const float RaggedShoulder = 0.45f;

        // Дальше этого рваный край асфальта и земли от ровного не отступает
        private const float RaggedEdge = 0.3f, RaggedDirt = 0.2f;

        // Радиус бордюра в углу, где сходятся две дороги: во дворе карман и проезд, на улице въезд
        private const float YardCorner = 3f, StreetCorner = 1.5f;

        private const float PatchStep = 9f, PatchChance = 0.34f;

        // Одна трещина на столько клеток дороги и тротуара, один скол кромки
        private const float CrackStep = 10f, PavementCrackStep = 8f, CrackKink = 0.3f;

        // Протоптанная середина дорожки, половина ширины
        private const float TreadWidth = 0.5f;

        // Перед асфальтом грунтовка шире: машины срезают углы
        private const float FlareWidth = 1.5f, FlareLength = 3f;

        // Машина ездит посередине
        private const float RutDistance = 1.7f, RutWidth = 0.75f;

        private readonly DistrictPlan _plan;
        private readonly List<Segment> _segments = new();

        // Середины пешеходных переходов вдоль каждой дороги
        private readonly Dictionary<int, List<float>> _zebras = new();
        private readonly Dictionary<int, List<(float along, int heading)>> _stopLines = new();

        // Концы улиц на перекрёстках
        private readonly HashSet<(int road, bool isEnd)> _tees = new();

        // Номера штрихов разметки, которые не попали на перекрёсток
        private readonly HashSet<(int road, int dash)> _dashes = new();

        // Заплатки, которые целиком лежат на прямом куске своей дороги. Середина считается вдоль и поперёк дороги
        private readonly Dictionary<(int road, int part), Rect> _patches = new();

        // Бордюрные камни, на месте которых к асфальту подходит грунтовка
        private readonly HashSet<(int road, int stone, float side)> _missingStones = new();

        // Трещины каждой дороги: место и форма считаются один раз, а не на каждый пиксель
        private Crack[][] _cracks;
        private const int CrackMargin = 3;

        private struct Crack {
            public float Start, Length, Slope, From, Branch, BranchStart;
            public int Seed;
            public bool HasBranch;
        }

        // Класс, а не структура: полей много, и копия на каждый пиксель стоила бы дороже самой проверки
        private class Segment {
            public int Road;
            public RoadLine Line;
            public Vector2 From, Along;
            public float Length, Start;

            // У тропы половина ширины, у дороги ноль
            public float TrailWidth;
            public bool IsPavedTrail;

            // Проезд у дома здесь кончается прямым краем, а не полукругом
            public bool IsStraightStart, IsStraightEnd;

            public bool IsFirst, IsLast;

            // Колея на этих концах дороги теряется в накатанной земле
            public bool IsStartLost, IsEndLost;
            public float Total;

            // Тангенсы половин поворота на концах и длина пройденного края справа и слева
            public float StartTurn, EndTurn, RightStart, LeftStart;
        }

        // Дороги рядом с точкой, по одной записи на дорогу. Записи переиспользуются и меняются местами только номерами:
        // каждую запись ссылки в объект отмечает сборщик мусора, и на миллионах пикселей это дороже самого рисунка
        private class NearRoads {
            private readonly List<Nearest> _records = new();
            private readonly List<int> _order = new();
            public readonly Nearest Spare = new();
            public int Count { get; private set; }
            public Nearest this[int index] => _records[_order[index]];

            public void Find(Vector2 point, Segment[] near) {
                Count = 0;
                foreach (Segment segment in near) {
                    if (_records.Count == Count) {
                        _order.Add(Count);
                        _records.Add(new Nearest());
                    }

                    Nearest found = this[Count];
                    Measure(segment, point, found);
                    int index = Count - 1;
                    while (index >= 0 && this[index].Road != segment.Road) {
                        index--;
                    }

                    if (index < 0) {
                        Count++;
                    } else if (IsCloser(found.Edge, found.Over, this[index].Edge, this[index].Over)) {
                        (_order[index], _order[Count]) = (_order[Count], _order[index]);
                    }
                }
            }

            public Nearest FindClosest(bool isPaved) {
                Nearest best = null;
                for (int i = 0; i < Count; i++) {
                    if (this[i].Line.IsPaved == isPaved && (best == null || this[i].Edge < best.Edge)) {
                        best = this[i];
                    }
                }

                return best;
            }
        }

        private class Nearest {
            public int Road;
            public RoadLine Line;

            // Расстояние от края асфальта, внутри дороги меньше нуля
            public float Edge, Along, Aside, Up;

            // Куда от дороги растёт расстояние
            public Vector2 Out;

            // Путь вдоль самого бордюра: на повороте внутренний край короче середины дороги, внешний длиннее
            public float Stone;

            // Насколько точка ушла за конец отрезка
            public float Over;

            // Дорога уже кончилась
            public bool IsBeyond;

            // Сколько до тупика
            public float ToDeadEnd;

            // С какой стороны от середины
            public float Side;
        }

        private readonly Dictionary<RoadLine, Rect> _bounds;
        private readonly Dictionary<RectInt, List<Vector3>> _islands;

        public RoadPainter(DistrictPlan plan) {
            _plan = plan;
            _islands = plan.Surfaces.Distinct().ToDictionary(s => s, s => SurfacePaint.GetIslands(s, plan.Objects));
            _bounds = plan.Roads.ToDictionary(r => r, r => {
                (Vector2 min, Vector2 max) = CityCurve.GetBounds(r.Points);
                return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
            });
        }

        // Ближе ли дорога к точке, чем reach. Далёкие отсеиваются по прямоугольнику вокруг дороги
        private bool IsNear(RoadLine road, Vector2 point, float reach) => IsInBounds(road, point, reach) && CityCurve.IsNear(road.Points, point, reach);

        private bool IsInBounds(RoadLine road, Vector2 point, float reach) {
            const float spare = 0.1f;
            Rect bounds = _bounds[road];
            reach += spare;
            return point.x > bounds.xMin - reach && point.x < bounds.xMax + reach && point.y > bounds.yMin - reach && point.y < bounds.yMax + reach;
        }

        private Vector2Int[] _cells;
        private Color32[][] _pictures;

        // Картинки можно считать в любом потоке, тайлы ставятся только в главном
        public void Prepare() {
            (_cells, _pictures) = PaintCells();
        }

        public void Paint(Tilemap tilemap) {
            foreach (int size in new[] { Pixels, WornPixels }) {
                SetTiles(tilemap, _cells, _pictures, size);
            }

            (_cells, _pictures) = (null, null);
        }

        private (Vector2Int[] cells, Color32[][] pictures) PaintCells() {
            new ApronPlanner(_plan).FindJoined();
            // У проезда своего номера нет, его узор зависит от места в городе
            foreach (RoadLine road in _plan.Roads.Where(r => r.Pattern == 0)) {
                Vector2Int start = Vector2Int.RoundToInt(road.Points[0]) + _plan.Origin;
                road.Pattern = 10000 + (start.x * 7919 + start.y) % 90000;
            }

            FindSegments();
            for (int i = 0; i < _plan.Roads.Count; i++) {
                if (_plan.Zebras.TryGetValue(_plan.Roads[i], out List<float> places)) {
                    _zebras[i] = places;
                }

                if (_plan.StopLines.TryGetValue(_plan.Roads[i], out List<(float along, int heading)> lines)) {
                    _stopLines[i] = lines;
                }
            }

            FindTees();
            FindDashes();
            FindPatches();
            FindMissingStones();
            FindMissingDriveStones();
            HashSet<Vector2Int> touched = new(_plan.RoadCells);
            foreach (Vector2Int cell in _plan.Paths) {
                touched.UnionWith(new RectInt(cell - Vector2Int.one, Vector2Int.one * 3).GetCells().Where(_plan.Area.Contains));
            }

            // Мощёная дорожка вдоль фасада никому не мешает, в занятых клетках её нет
            foreach (Vector2Int cell in _plan.Trails.Where(t => t.IsPaved).SelectMany(t => t.GetCells()).Concat(_plan.Surfaces.Concat(_plan.Lots).SelectMany(s => s.GetCells())).Concat(_plan.Markings.SelectMany(GetCells)).Where(_plan.Area.Contains)) {
                touched.Add(cell);
            }

            touched.UnionWith(_plan.ApronCells);
            HashSet<Vector2Int> houses = new(_plan.Houses.SelectMany(h => h.Plan.GetBlocks().SelectMany(b => new RectInt(b.position + h.Position, b.size).GetCells())));
            // Полоса чуть заходит под стены
            HashSet<Vector2Int> walls = new(_plan.Aprons.SelectMany(a => a.Blocks).SelectMany(b => b.GetCells().Where(c => c.x == b.xMin || c.y == b.yMin || c.x == b.xMax - 1 || c.y == b.yMax - 1)));
            walls.ExceptWith(touched);
            touched.UnionWith(walls);
            // Скруглённый угол у кармана шире самих дорог
            foreach (RoadLine pocket in _plan.Roads.Where(r => r.IsPocket)) {
                Vector2 reach = Vector2.one * (pocket.Width / 2f + YardCorner);
                RectInt area = new() { min = Vector2Int.FloorToInt(Vector2.Min(pocket.Points[0], pocket.Points[^1]) - reach), max = Vector2Int.CeilToInt(Vector2.Max(pocket.Points[0], pocket.Points[^1]) + reach) };
                area.ClampToBounds(_plan.Area);
                touched.UnionWith(area.GetCells().Where(c => !houses.Contains(c)));
            }

            foreach (WornGround worn in _plan.Worn) {
                Vector2 reach = Vector2.one * worn.Radius;
                RectInt area = new() { min = Vector2Int.FloorToInt(Vector2.Min(worn.From, worn.To) - reach), max = Vector2Int.CeilToInt(Vector2.Max(worn.From, worn.To) + reach) };
                area.ClampToBounds(_plan.Area);
                touched.UnionWith(area.GetCells().Where(c => worn.GetDepth(c) > WornGround.Reach && !houses.Contains(c)));
            }

            FindCracks();
            touched.RemoveWhere(c => !_plan.Owns(c));
            Vector2Int[] cells = touched.ToArray();
            Color32[][] pictures = new Color32[cells.Length][];
            Parallel.For(0, cells.Length, i => pictures[i] = walls.Contains(cells[i]) ? PaintUnderWall(cells[i]) : PaintCell(cells[i]));
            return (cells, pictures);
        }

        // Соседние клетки собраны в квадраты: тайлов в шестнадцать раз меньше, а создаются они долго
        private static void SetTiles(Tilemap tilemap, Vector2Int[] cells, Color32[][] pictures, int size) {
            // В одном квадрате бывают картинки обоих размеров, поэтому их тайлы стоят в разных клетках квадрата
            Vector2Int anchor = size == Pixels ? Vector2Int.zero : Vector2Int.right;
            Dictionary<Vector2Int, List<int>> blocks = new();
            for (int i = 0; i < cells.Length; i++) {
                if (pictures[i]?.Length != size * size) {
                    continue;
                }

                Vector2Int block = new(cells[i].x / Block, cells[i].y / Block);
                if (!blocks.TryGetValue(block, out List<int> inside)) {
                    blocks[block] = inside = new List<int>();
                }

                inside.Add(i);
            }

            Vector2Int[] places = blocks.Keys.ToArray();
            Color32[][] joined = new Color32[places.Length][];
            Parallel.For(0, places.Length, i => {
                joined[i] = new Color32[size * Block * size * Block];
                foreach (int index in blocks[places[i]]) {
                    Vector2Int inside = (cells[index] - places[i] * Block) * size;
                    for (int y = 0; y < size; y++) {
                        System.Array.Copy(pictures[index], y * size, joined[i], (inside.y + y) * size * Block + inside.x, size);
                    }
                }
            });

            Sprite[] sprites = CreateSprites(joined, size, (anchor + Vector2.one / 2f) / Block);
            TileBase[] tiles = new TileBase[places.Length];
            for (int i = 0; i < tiles.Length; i++) {
                // Имя Tile занято старым классом
                UnityEngine.Tilemaps.Tile tile = ScriptableObject.CreateInstance<UnityEngine.Tilemaps.Tile>();
                tile.sprite = sprites[i];
                tile.colliderType = UnityEngine.Tilemaps.Tile.ColliderType.None;
                tiles[i] = tile;
            }

            tilemap.SetTiles(places.Select(p => (Vector3Int)(p * Block + anchor)).ToArray(), tiles);
        }

        private void FindDashes() {
            const float gap = 1f;
            for (int road = 0; road < _plan.Roads.Count; road++) {
                RoadLine line = _plan.Roads[road];
                int count = line.HasMarking ? Mathf.FloorToInt(CityCurve.GetLength(line.Points) / DashStep) : 0;
                for (int dash = 0; dash < count; dash++) {
                    Vector2 from = CityCurve.GetPoint(line.Points, dash * DashStep).point, to = CityCurve.GetPoint(line.Points, dash * DashStep + DashLength).point;
                    bool isOnZebra = _zebras.TryGetValue(road, out List<float> places) && places.Any(p => p > dash * DashStep - ZebraPlanner.Width && p < dash * DashStep + DashLength + ZebraPlanner.Width);
                    if (!isOnZebra && _plan.Roads.All(r => r == line || !IsNear(r, from, r.Width / 2f + gap) && !IsNear(r, to, r.Width / 2f + gap))) {
                        _dashes.Add((road, dash));
                    }
                }
            }
        }

        private void FindPatches() {
            for (int road = 0; road < _plan.Roads.Count; road++) {
                RoadLine line = _plan.Roads[road];
                int count = line.IsPaved ? Mathf.CeilToInt(CityCurve.GetLength(line.Points) / PatchStep) : 0;
                int shift = Mathf.RoundToInt(line.Skipped / PatchStep);
                for (int part = 0; part < count; part++) {
                    if (GetHash(part + shift, line.Pattern, 0) >= PatchChance) {
                        continue;
                    }

                    // Залитая яма, раскоп поперёк дороги, новая полоса или просто кусок побольше
                    float kind = GetHash(part + shift, line.Pattern, 5), long01 = GetHash(part + shift, line.Pattern, 1), wide01 = GetHash(part + shift, line.Pattern, 2);
                    (float length, float width) = kind < 0.4f ? (0.8f + long01, 0.7f + 0.8f * wide01)
                        : kind < 0.6f ? (1.2f + 0.9f * long01, line.Width)
                        : kind < 0.78f ? (5f + 3.5f * long01, line.Width / 2f)
                        : (2f + 2.5f * long01, 1.4f + 1.4f * wide01);
                    float spare = line.Width - width, middle = spare < 0.1f ? 0f : (GetHash(part + shift, line.Pattern, 3) - 0.5f) * (spare - 1f);
                    if (kind is >= 0.6f and < 0.78f) {
                        middle = GetHash(part + shift, line.Pattern, 3) < 0.5f ? -width / 2f : width / 2f;
                    }

                    float start = (part + GetHash(part + shift, line.Pattern, 4)) * PatchStep - GetHash(part + shift, line.Pattern, 4) * length;
                    Rect patch = new(start, middle - width / 2f, length, width);
                    if (IsOnStraightRoad(road, patch)) {
                        _patches.Add((road, part), patch);
                    }
                }
            }
        }

        // На повороте, у торца и на стыке с другой дорогой прямоугольник вышел бы изогнутым или обрезанным
        private bool IsOnStraightRoad(int road, Rect patch) {
            const float margin = 0.5f, tolerance = 0.12f;
            const int steps = 6;
            RoadLine line = _plan.Roads[road];
            Vector2 center = CityCurve.GetPoint(line.Points, patch.center.x).point;
            Segment[] paved = _segments.Where(s => s.Line is { IsPaved: true } && GetDistance(s, center) < s.Line.Width + patch.width).ToArray();
            NearRoads found = new();
            for (int i = 0; i <= steps; i++) {
                float along = Mathf.Lerp(patch.xMin - margin, patch.xMax + margin, i / (float)steps);
                (Vector2 point, Vector2 direction) = CityCurve.GetPoint(line.Points, along);
                foreach (float side in new[] { patch.yMin - margin, patch.center.y, patch.yMax + margin }) {
                    found.Find(point + Vector2.Perpendicular(direction) * side, paved);
                    if (found.FindClosest(true) is not { } nearest || nearest.Road != road || Mathf.Abs(nearest.Along - along) > tolerance || Mathf.Abs(nearest.Side * nearest.Aside - side) > tolerance) {
                        return false;
                    }
                }
            }

            return true;
        }

        // Камень либо лежит целиком, либо его нет
        private void FindMissingStones() {
            for (int road = 0; road < _plan.Roads.Count; road++) {
                RoadLine line = _plan.Roads[road];
                int count = line.HasSidewalks ? Mathf.CeilToInt(CityCurve.GetLength(line.Points)) : 0;
                for (int stone = 0; stone < count; stone++) {
                    (Vector2 point, Vector2 direction) = CityCurve.GetPoint(line.Points, stone + 0.5f);
                    foreach (float side in new[] { -1f, 1f }) {
                        Vector2 place = point + Vector2.Perpendicular(direction) * side * line.Width / 2f;
                        if (_plan.Roads.Any(r => !r.IsPaved && IsNear(r, place, r.Width / 2f + RoadLine.ShoulderWidth + FlareWidth))) {
                            _missingStones.Add((road, stone, side));
                        }
                    }
                }
            }
        }

        private void FindMissingDriveStones() {
            const float step = 0.1f;
            Nearest found = new();
            foreach (Segment segment in _segments.Where(s => s.Line is { IsDrive: true })) {
                float half = segment.Line.Width / 2f, before = segment.IsStraightStart ? half : 0f, after = segment.IsStraightEnd ? half : 0f;
                for (float along = -before; along <= segment.Length + after; along += step) {
                    foreach (float side in new[] { -1f, 1f }) {
                        Vector2 place = segment.From + segment.Along * along + Vector2.Perpendicular(segment.Along) * side * half;
                        if (_plan.Roads.Any(r => !r.IsPaved && IsNear(r, place, r.Width / 2f + RoadLine.ShoulderWidth + FlareWidth))) {
                            Measure(segment, place, found);
                            _missingStones.Add((segment.Road, Mathf.FloorToInt(found.Stone), found.Side));
                        }
                    }
                }
            }
        }

        // Половина поворота в точке: плюс — налево
        private static float GetHalfTurn(List<Vector2> points, int index) {
            return index <= 0 || index >= points.Count - 1 ? 0f : Mathf.Tan(Vector2.SignedAngle(points[index] - points[index - 1], points[index + 1] - points[index]) * Mathf.Deg2Rad / 2f);
        }

        // Колея грунтовки доходит до ближней колеи другой грунтовки и там кончается
        private List<Vector2> GetJoined(RoadLine line, out bool isStartLost, out bool isEndLost) {
            isStartLost = isEndLost = false;
            List<Vector2> points = new(line.Points);
            if (line.IsPaved || line.IsYard) {
                return points;
            }

            points.Reverse();
            isStartLost = !TryJoinEnd(points, line);
            points.Reverse();
            isEndLost = !TryJoinEnd(points, line);
            return points;
        }

        // false — тупик
        private bool TryJoinEnd(List<Vector2> points, RoadLine line) {
            const float step = 0.25f, toRoadEnd = 4f, maxTrim = 14f, maxGap = 3f, onAsphalt = 2.5f;
            Vector2 tip = points[^1];
            foreach (RoadLine paved in _plan.Roads.Where(r => r.IsPaved)) {
                (float distance, float along) = CityCurve.GetNearest(paved.Points, tip);
                if (distance >= paved.Reach + maxGap) {
                    continue;
                }

                // Колея доходит до самого асфальта и чуть заезжает на него
                float inside = Mathf.Max(0f, paved.Width / 2f - onAsphalt);
                if (distance > inside + step) {
                    Vector2 middle = CityCurve.GetPoint(paved.Points, along).point;
                    points.Add(middle + (tip - middle).normalized * inside);
                }

                return true;
            }

            foreach (RoadLine other in _plan.Roads.Where(r => r != line && !r.IsPaved && !r.IsYard)) {
                (float distance, float along) = CityCurve.GetNearest(other.Points, points[^1]);
                if (distance > other.Reach + maxGap || along < toRoadEnd || along > CityCurve.GetLength(other.Points) - toRoadEnd) {
                    continue;
                }

                if (distance > RutDistance) {
                    Vector2 middle = CityCurve.GetPoint(other.Points, along).point;
                    points.Add(middle + (points[^1] - middle).normalized * RutDistance);
                    return true;
                }

                float length = CityCurve.GetLength(points);
                for (float back = step; back < Mathf.Min(maxTrim, length - 1f); back += step) {
                    Vector2 point = CityCurve.GetPoint(points, length - back).point;
                    if (CityCurve.GetNearest(other.Points, point).distance < RutDistance) {
                        continue;
                    }

                    float left = back;
                    while (points.Count > 2 && Vector2.Distance(points[^1], points[^2]) <= left) {
                        left -= Vector2.Distance(points[^1], points[^2]);
                        points.RemoveAt(points.Count - 1);
                    }

                    points[^1] = point;
                    return true;
                }

                return true;
            }

            return false;
        }

        // Плитка, не дошедшая до соседней дорожки меньше чем на клетку, продолжается до неё: травы между двумя бортиками не остаётся
        private List<Vector2> GetJoinedTrail(TrailLine line) {
            const float gap = 1f;
            List<Vector2> points = new(line.Points);
            foreach (bool isStart in new[] { true, false }) {
                Vector2 end = isStart ? points[0] : points[^1];
                foreach (TrailLine other in _plan.Trails.Where(t => t != line && t.IsPaved && !t.IsPatch)) {
                    (float distance, float along) = CityCurve.GetNearest(other.Points, end);
                    if (distance > other.HalfWidth && distance < other.HalfWidth + line.HalfWidth + gap) {
                        points.Insert(isStart ? 0 : points.Count, CityCurve.GetPoint(other.Points, along).point);
                        break;
                    }
                }
            }

            return points;
        }

        private void FindSegments() {
            for (int road = 0; road < _plan.Roads.Count; road++) {
                RoadLine line = _plan.Roads[road];
                List<Vector2> points = GetJoined(line, out bool isStartLost, out bool isEndLost);
                float total = CityCurve.GetLength(points);
                float start = 0f, right = 0f, left = 0f, half = line.Width / 2f;
                for (int i = 1; i < points.Count; i++) {
                    Vector2 along = points[i] - points[i - 1];
                    float length = along.magnitude;
                    float startTurn = line.IsDrive ? GetHalfTurn(line.Points, i - 1) : 0f, endTurn = line.IsDrive ? GetHalfTurn(line.Points, i) : 0f;
                    if (length > 0.01f) {
                        _segments.Add(new Segment { Road = road, Line = line, From = points[i - 1], Along = along / length, IsFirst = i == 1, IsLast = i == points.Count - 1, IsStartLost = isStartLost, IsEndLost = isEndLost, Total = total, Length = length, Start = start, IsStraightStart = line.IsDrive && i == 1, IsStraightEnd = line.IsDrive && i == line.Points.Count - 1,
                            StartTurn = startTurn, EndTurn = endTurn, RightStart = right, LeftStart = left });
                    }

                    start += length;
                    right += length + (startTurn + endTurn) * half;
                    left += length - (startTurn + endTurn) * half;
                }
            }

            foreach (TrailLine line in _plan.Trails) {
                List<Vector2> trail = line.IsPaved && !line.IsPatch ? GetJoinedTrail(line) : line.Points;
                float start = 0f;
                for (int i = 1; i < trail.Count; i++) {
                    Vector2 along = trail[i] - trail[i - 1];
                    _segments.Add(new Segment { From = trail[i - 1], Along = along.normalized, Length = along.magnitude, Start = start, TrailWidth = line.HalfWidth, IsPavedTrail = line.IsPaved });
                    start += along.magnitude;
                }
            }
        }

        private Color32[] PaintUnderWall(Vector2Int cell) {
            ApronPlan[] aprons = _plan.Aprons.Where(a => a.Blocks.Any(b => b.Contains(cell))).ToArray();
            Color32[] pixels = new Color32[Pixels * Pixels];
            for (int i = 0; i < pixels.Length; i++) {
                pixels[i] = ApronPaint.GetColor(cell + new Vector2((i % Pixels + 0.5f) * Pixel - 0.5f, (i / Pixels + 0.5f) * Pixel - 0.5f), aprons);
            }

            return pixels;
        }

        // null — в клетке ничего не видно
        private Color32[] PaintCell(Vector2Int cell) {
            const float half = 0.75f, straight = 0.01f;
            List<Segment> allNear = new(), allTrails = new(), allPaths = new();
            foreach (Segment segment in _segments) {
                bool isTrail = segment.Line == null;
                if (GetDistance(segment, cell) < (isTrail ? segment.TrailWidth : segment.Line.Reach + (segment.Line.IsDrive ? YardCorner : FlareWidth)) + half + RaggedShoulder) {
                    (!isTrail ? allNear : segment.IsPavedTrail ? allPaths : allTrails).Add(segment);
                }
            }

            // Дальше их перебирают на каждый пиксель, по массиву это быстрее
            Segment[] near = allNear.ToArray(), trails = allTrails.ToArray(), paths = allPaths.ToArray();

            // Без асфальта рядом вся клетка нарисована крупными пикселями земли
            Color32[] ragged = PaintWorn(cell);
            Rect inside = new(cell.x - half, cell.y - half, 2f * half, 2f * half);
            RectInt[] surfaces = _plan.Surfaces.Where(s => inside.Overlaps(new Rect(s.xMin - 0.5f, s.yMin - 0.5f, s.width, s.height))).ToArray();
            RectInt[] lots = _plan.Lots.Where(s => inside.Overlaps(new Rect(s.xMin - 0.5f, s.yMin - 0.5f, s.width, s.height))).ToArray();
            Rect[] markings = _plan.Markings.Where(inside.Overlaps).ToArray();
            ApronPlan[] aprons = _plan.Aprons.Where(a => a.IsNear(cell)).ToArray();
            int size = near.Any(s => s.Line.IsPaved || s.Line.IsTrack) || paths.Length + surfaces.Length + lots.Length + markings.Length + aprons.Length > 0 ? Pixels : WornPixels, step = Pixels / size;
            if (size == WornPixels && near.Length == 0 && trails.Length == 0) {
                return ragged;
            }

            float pixel = 1f / size;
            Color32[] pixels = new Color32[size * size];
            NearRoads roads = new(), ground = new();
            Segment[] streets = near.Where(s => s.Line.HasSidewalks).ToArray();
            // У косой дорожки просвет сужается клином, его не заливают
            Segment[] evenPaths = paths.Where(s => Mathf.Min(Mathf.Abs(s.Along.x), Mathf.Abs(s.Along.y)) < straight).ToArray();
            bool isEmpty = true, hasGround = near.Any(s => !s.Line.IsPaved || s.Line.IsRough), isSlanted = size == Pixels && near.Any(s => s.Line.IsPaved && Mathf.Min(Mathf.Abs(s.Along.x), Mathf.Abs(s.Along.y)) > straight);
            for (int y = 0; y < size; y++) {
                for (int x = 0; x < size; x++) {
                    Color32 color = GetPixel(GetPoint(x, y), x, y);
                    isEmpty &= color.a == 0;
                    pixels[y * size + x] = color;
                }
            }

            return isEmpty ? null : isSlanted ? Smooth() : pixels;

            Vector2 GetPoint(int x, int y) => cell + new Vector2((x + 0.5f) * pixel - 0.5f, (y + 0.5f) * pixel - 0.5f);

            // Косая линия без промежуточных тонов видна лесенкой, поэтому пиксели на границе двух цветов складываются из четырёх четвертей
            Color32[] Smooth() {
                const float quarter = Pixel / 4f;
                Color32[] smooth = (Color32[])pixels.Clone();
                for (int i = 0; i < pixels.Length; i++) {
                    int x = i % size, y = i / size;
                    bool isInside = x > 0 && y > 0 && x < size - 1 && y < size - 1;
                    if (isInside && pixels[i].Equals(pixels[i - 1]) && pixels[i].Equals(pixels[i + 1]) && pixels[i].Equals(pixels[i - size]) && pixels[i].Equals(pixels[i + size])) {
                        continue;
                    }

                    Vector2 point = GetPoint(x, y);
                    Color32 left = Mix(GetPixel(point + new Vector2(-quarter, -quarter), x, y), GetPixel(point + new Vector2(-quarter, quarter), x, y));
                    smooth[i] = Mix(left, Mix(GetPixel(point + new Vector2(quarter, -quarter), x, y), GetPixel(point + new Vector2(quarter, quarter), x, y)));
                }

                return smooth;
            }

            Color32 GetPixel(Vector2 point, int x, int y) {
                Color32 color = near.Length > 0 ? GetColor(point, near, hasGround, roads, ground) : default;
                color = AddLot(point, color, lots);
                if (color.a == 0) {
                    color = GetSurface(point, surfaces);
                }

                // Дорожка к двери доходит до отмостки, проезд её закрывает
                if (aprons.Length > 0 && (color.a == 0 || IsEarth(color)) && ApronPaint.GetColor(point, aprons, out bool isBeyond) is { a: > 0 } apron) {
                    color = apron;
                    // Тротуар вдоль дома остаётся сверху
                    if (isBeyond && AddPath(point, default, paths) is { a: > 0 } path) {
                        color = path;
                    }
                }

                if (paths.Length > 0) {
                    // Бордюр проезда понижен только на прямом месте и под прямой дорожкой, иначе она упирается в него
                    bool isDrive = color.a > 0 && roads.FindClosest(true) is { Line: { IsDrive: true } };
                    if (!isDrive || !IsRoundCorner()) {
                        color = AddPath(point, color, isDrive ? evenPaths : paths);
                    }
                }

                // Травы уже ладони между двумя бордюрами не бывает
                if (color.a == 0 && (surfaces.Length + paths.Length > 0 || aprons.Length > 0 && streets.Length > 0) && IsNarrowGap(point)) {
                    color = Kerb;
                }

                if (color.a == 0) {
                    color = GetTrail(Snap(point), trails);
                }

                // Линии только на асфальте и на траве поля, за бордюр стоянки они не заходят
                if ((color.a == 0 && lots.Length == 0 || IsAsphalt(color)) && IsOnMarking(point, markings)) {
                    color = Marking;
                }

                if (color.a == 0 && ragged != null) {
                    color = ragged[y * step / 2 * WornPixels + x * step / 2];
                }

                return color.Equals(Asphalt) ? GetFaded(point) : color;
            }

            // Обочина и щебень бурые, асфальт и камень серые. Насыпи поверх отмостки нет
            static bool IsEarth(Color32 color) => color.r > color.b + 10;

            bool IsRoundCorner() => roads.FindClosest(true) is { } street && (Mathf.Min(Mathf.Abs(street.Out.x), Mathf.Abs(street.Out.y)) > straight || RoundCorner(street, roads).edge < street.Edge);

            bool IsNarrowGap(Vector2 point) {
                const float reach = 7f * Pixel;
                return IsBetween(Vector2.up * reach) || IsBetween(Vector2.right * reach);

                // Выемка в крае самой отмостки — не щель
                bool IsBetween(Vector2 away) => IsPaved(point + away) ? IsPaved(point - away) || IsApron(point - away) : IsApron(point + away) && IsPaved(point - away);
            }

            bool IsApron(Vector2 point) => aprons.Length > 0 && ApronPaint.GetColor(point, aprons).a > 0;

            bool IsPaved(Vector2 point) {
                Color32 color = streets.Length > 0 ? GetColor(point, streets, false, roads, ground) : default;
                return color.a > 0 || AddPath(point, GetSurface(point, surfaces), evenPaths).a > 0;
            }
        }

        // Прозрачное своего цвета не добавляет
        private static Color32 Mix(Color32 a, Color32 b) {
            int sum = a.a + b.a;
            return sum == 0 ? default : new Color32((byte)((a.r * a.a + b.r * b.a) / sum), (byte)((a.g * a.a + b.g * b.a) / sum), (byte)((a.b * a.a + b.b * b.a) / sum), (byte)(sum / 2));
        }

        private static IEnumerable<Vector2Int> GetCells(Rect area) {
            RectInt cells = new() { min = Vector2Int.FloorToInt(area.min), max = Vector2Int.CeilToInt(area.max) + Vector2Int.one };
            return cells.GetCells();
        }

        // Здесь и дальше без лямбд: на каждый пиксель они выделяют память
        private static bool IsOnMarking(Vector2 point, Rect[] markings) {
            foreach (Rect marking in markings) {
                if (marking.Contains(point)) {
                    return true;
                }
            }

            return false;
        }

        // Плитка с бордюрным камнем по краям. На стыке с тротуаром его кромка прерывается
        private static Color32 AddPath(Vector2 point, Color32 under, Segment[] paths) {
            const float edge = 5f * Pixel;
            const int slab = 16;
            bool isSidewalkEdge = under.Equals(PavementLine) || under.Equals(Kerb);
            if (paths.Length == 0 || under.a > 0 && !isSidewalkEdge) {
                return under;
            }

            float inside = float.MinValue;
            foreach (Segment path in paths) {
                inside = Mathf.Max(inside, path.TrailWidth - GetDistance(path, point));
            }

            if (inside <= 0f) {
                return under;
            }

            if (inside < edge) {
                return under.a > 0 ? under : inside < Pixel ? PavementLine : Kerb;
            }

            int x = Mathf.FloorToInt(point.x * Pixels), y = Mathf.FloorToInt(point.y * Pixels);
            // Ряды плит сдвинуты на половину
            int row = Mathf.FloorToInt(y / (float)slab), shifted = x + (row % 2 == 0 ? 0 : slab / 2);
            bool isSeam = y - row * slab == 0 || shifted - Mathf.FloorToInt(shifted / (float)slab) * slab == 0;
            return isSeam ? SlabSeam : GetHash(Mathf.FloorToInt(shifted / (float)slab), row, 60) > 0.8f ? SlabLight : Pavement;
        }

        // Сколько до края прямоугольника со скруглёнными углами. Снаружи меньше нуля
        private static float GetInside(Vector2 point, RectInt area, float corner) {
            Vector2 half = (Vector2)area.size / 2f, offset = point - (area.center - Vector2.one / 2f);
            Vector2 beyond = new(Mathf.Abs(offset.x) - half.x + corner, Mathf.Abs(offset.y) - half.y + corner);
            return corner - Vector2.Max(beyond, Vector2.zero).magnitude - Mathf.Min(0f, Mathf.Max(beyond.x, beyond.y));
        }

        // Асфальт стоянки. Там, где в неё входит проезд, бордюра нет
        private static Color32 AddLot(Vector2 point, Color32 under, RectInt[] lots) {
            const float corner = 2.5f;
            foreach (RectInt lot in lots) {
                float inside = GetInside(point, lot, corner);
                if (inside <= 0f || IsAsphalt(under) || under.Equals(Marking)) {
                    continue;
                }

                return inside > KerbWidth ? Asphalt : under.a > 0 ? under : inside < Pixel || inside > KerbWidth - Pixel ? KerbLine : Kerb;
            }

            return under;
        }

        // Крошка с бордюром вокруг, углы скруглены
        private Color32 GetSurface(Vector2 point, RectInt[] surfaces) {
            const float corner = 1.5f, kerb = 4f * Pixel;
            foreach (RectInt area in surfaces) {
                float inside = GetInside(point, area, corner);
                if (inside <= 0f) {
                    continue;
                }

                if (inside < kerb + Pixel) {
                    return inside < Pixel || inside > kerb ? KerbLine : Kerb;
                }

                return SurfacePaint.GetColor(_plan.SurfaceKinds.GetValueOrDefault(area), area, point, _islands[area]);
            }

            return default;
        }

        // null — земля нетронута
        private Color32[] PaintWorn(Vector2Int cell) {
            List<WornGround> worn = _plan.Worn.Where(w => w.GetDepth(cell) > WornGround.Reach).ToList();
            if (worn.Count == 0) {
                return null;
            }

            const float pixel = 1f / WornPixels;
            Color32[] pixels = new Color32[WornPixels * WornPixels];
            bool isEmpty = true;
            for (int i = 0; i < pixels.Length; i++) {
                pixels[i] = GetWorn(cell + new Vector2((i % WornPixels + 0.5f) * pixel - 0.5f, (i / WornPixels + 0.5f) * pixel - 0.5f), worn);
                isEmpty &= pixels[i].a == 0;
            }

            return isEmpty ? null : pixels;
        }

        private static float GetDistance(Segment segment, Vector2 point) {
            Vector2 offset = point - segment.From;
            float part = Mathf.Clamp(Vector2.Dot(offset, segment.Along), 0f, segment.Length);
            return (offset - segment.Along * part).magnitude;
        }

        private static void Measure(Segment segment, Vector2 point, Nearest found) {
            Vector2 offset = point - segment.From;
            float half = segment.Line.Width / 2f, along = Vector2.Dot(offset, segment.Along), part = Mathf.Clamp(along, 0f, segment.Length);
            float across = segment.Along.x * offset.y - segment.Along.y * offset.x;
            Vector2 aside = offset - segment.Along * part;
            float distance = aside.magnitude;
            found.Road = segment.Road;
            // Та же дорога почти всегда: лишняя запись ссылки не бесплатна
            if (found.Line != segment.Line) {
                found.Line = segment.Line;
            }

            found.Edge = distance - half;
            found.Along = segment.Start + part;
            found.Aside = distance;
            found.Out = distance > 0f ? aside / distance : Vector2.zero;
            found.Up = distance > 0f ? aside.y / distance : 0f;
            found.Side = across > 0f ? 1f : -1f;
            found.Over = Mathf.Abs(along - part);
            found.ToDeadEnd = Mathf.Min(segment.IsStartLost ? segment.Start + part : float.MaxValue, segment.IsEndLost ? segment.Total - segment.Start - part : float.MaxValue);
            found.IsBeyond = segment.IsFirst && along < 0f || segment.IsLast && along > segment.Length;
            float startCut = segment.StartTurn * half * found.Side, endCut = segment.EndTurn * half * found.Side;
            found.Stone = (across > 0f ? segment.LeftStart : segment.RightStart) + Mathf.Clamp(along, startCut, segment.Length - endCut) - startCut;
            if (along < 0f && segment.IsStraightStart || along > segment.Length && segment.IsStraightEnd) {
                // Углы чуть скруглены
                const float corner = 1.2f;
                Vector2 beyond = new(Mathf.Abs(across) - half + corner, Mathf.Abs(along - part) - half + corner), outside = Vector2.Max(beyond, Vector2.zero);
                found.Edge = outside.magnitude + Mathf.Min(0f, Mathf.Max(beyond.x, beyond.y)) - corner;
                Vector2 normal = outside.sqrMagnitude > 0f ? outside.normalized : beyond.x > beyond.y ? Vector2.right : Vector2.up;
                Vector2 end = segment.Along * Mathf.Sign(along - part), side = Vector2.Perpendicular(segment.Along) * Mathf.Sign(across);
                found.Out = side * normal.x + end * normal.y;
                found.Up = found.Out.y;
                // Камни идут вдоль края: по боку до угла, по дуге угла и по торцу
                float straight = half - corner;
                float walked = normal.y == 0f ? Mathf.Abs(along - part) : straight + Mathf.Atan2(normal.y, normal.x) * corner + (normal.x > 0f ? 0f : straight - Mathf.Abs(across));
                found.Along = segment.Start + part + Mathf.Sign(along - part) * walked;
                found.Stone += Mathf.Sign(along - part) * walked;
            }
        }

        // На внешней стороне поворота оба отрезка одинаково близко, делим её пополам
        private static bool IsCloser(float edge, float over, float bestEdge, float bestOver) {
            const float same = 0.0001f;
            return edge < bestEdge - same || edge < bestEdge + same && over < bestOver;
        }

        private Color32 GetColor(Vector2 point, Segment[] near, bool hasGround, NearRoads roads, NearRoads ground) {
            roads.Find(point, near);
            // У земли край крупнее, чем у асфальта: пиксель вдвое больше
            Vector2 snapped = Snap(point);
            Nearest street = roads.FindClosest(true), dirt = null;
            float toAsphalt = float.MaxValue;
            if (hasGround) {
                ground.Find(snapped, near);
                dirt = ground.FindClosest(false);
                toAsphalt = ground.FindClosest(true)?.Edge ?? float.MaxValue;
            }

            if (street != null) {
                (float edge, float up) = RoundCorner(street, roads);
                // Торец проезда выходит на грунтовку без бордюра
                bool isOpening = _missingStones.Contains((street.Road, Mathf.FloorToInt(street.Stone), street.Side));
                if (street.Line.IsRough) {
                    return GetRough(snapped, street, dirt, roads, ground, toAsphalt);
                }

                if (edge < 0f) {
                    bool isDriveEnd = street.Line.IsDrive && dirt is { Edge: < RoadLine.ShoulderWidth + FlareWidth };
                    return dirt != null && (isOpening || isDriveEnd) && GetDirtOnAsphalt(snapped, dirt, -toAsphalt, ground, street.Line.IsDrive ? isOpening ? Mathf.Clamp01(GetTongueWidth(snapped, street) * 2f) : 1f : null) is { a: > 0 } spread ? spread : GetAsphalt(street);
                }

                Color32 kerb = GetKerb(point, street, edge, up, near, roads.Spare);
                if (kerb.a > 0) {
                    isOpening |= street.Line.IsDrive && dirt is { Edge: < RoadLine.ShoulderWidth };
                    // Земля подходит к торцу последнего камня
                    if (isOpening && street.Line.IsDrive && dirt != null && !IsOnShoulder(snapped, dirt, toAsphalt) && edge > GetTongueWidth(snapped, street)) {
                        return default;
                    }

                    return !isOpening ? kerb : dirt != null ? GetDirtRoad(snapped, dirt, ground, true) : default;
                }
            }

            if (dirt is { Line: { IsTrack: true } }) {
                return GetTrack(roads.FindClosest(false));
            }

            if (dirt != null && IsOnShoulder(snapped, dirt, toAsphalt)) {
                return GetDirtRoad(snapped, dirt, ground, toAsphalt < 1f);
            }

            return street != null ? GetSidewalk(street.Edge, roads) : default;
        }

        // Асфальт с неровным краем, за ним узкая полоса щебня. Чужой тротуар и грунтовка подходят вплотную
        private Color32 GetRough(Vector2 point, Nearest street, Nearest dirt, NearRoads roads, NearRoads ground, float toAsphalt) {
            // Глубже край уже не крошится
            if (street.Edge < -RaggedEdge) {
                return GetAsphalt(street);
            }

            float broken = (GetNoise(point, 1.3f) - 0.5f) * 0.28f + (GetNoise(point, 4.7f) - 0.5f) * 0.12f;
            if (street.Edge + broken < 0f) {
                return GetAsphalt(street);
            }

            Color32 sidewalk = GetSidewalk(street.Edge, roads);
            if (sidewalk.a > 0) {
                return sidewalk;
            }

            if (dirt != null && IsOnShoulder(point, dirt, toAsphalt)) {
                return GetDirtRoad(point, dirt, ground, true);
            }

            float width = RoadLine.ShoulderWidth + RaggedShoulder * (GetNoise(point, 0.8f) - 0.5f) * 2f + 0.25f * (GetNoise(point, 4.7f) - 0.5f);
            return street.Edge < width ? GetNoise(point, 5.3f) > 0.62f ? DirtOnAsphalt : GetDirt(point.x, point.y) : default;
        }

        // Красное покрытие с белыми линиями между дорожками
        private static Color32 GetTrack(Nearest road) {
            const float kerb = 4f * Pixel, line = 0.09f;
            const int lanes = 3;
            if (road.Edge >= 0f) {
                return default;
            }

            if (road.Edge > -kerb) {
                return road.Edge > -Pixel ? KerbLine : Kerb;
            }

            float across = (road.Side * road.Aside + road.Line.Width / 2f) / road.Line.Width * lanes, toLine = Mathf.Abs(across - Mathf.Round(across));
            bool isLine = Mathf.RoundToInt(across) is > 0 and < lanes && toLine * road.Line.Width / lanes < line;
            return isLine ? Marking : Rubber;
        }

        // У последнего камня проезда земля начинается от самого асфальта и расходится клином
        private float GetTongueWidth(Vector2 point, Nearest road) {
            const float slope = 0.8f;
            int stone = Mathf.FloorToInt(road.Stone);
            float inside = road.Stone - stone, distance = float.MaxValue;
            if (!_missingStones.Contains((road.Road, stone - 1, road.Side))) {
                distance = inside;
            }

            if (!_missingStones.Contains((road.Road, stone + 1, road.Side))) {
                distance = Mathf.Min(distance, 1f - inside);
            }

            return distance * slope + 0.12f * (GetNoise(point, 3.3f) - 0.5f);
        }

        // Два бордюра не сходятся под острым углом: угол между дорогами скруглён, узкий клин травы залит асфальтом
        private static (float edge, float up) RoundCorner(Nearest street, NearRoads roads) {
            float edge = street.Edge, up = street.Up;
            if (edge <= 0f || street.Line.IsRough) {
                return (edge, up);
            }

            for (int i = 0; i < roads.Count; i++) {
                Nearest road = roads[i];
                if (road.Road == street.Road || !road.Line.IsPaved || road.Line.IsRough) {
                    continue;
                }

                // Дороги, которые продолжают друг друга, угла не образуют
                float radius = (street.Line.IsDrive && road.Line.IsDrive ? YardCorner : StreetCorner) * Mathf.Clamp01((1f - Vector2.Dot(street.Out, road.Out)) * 1.5f);
                if (street.Edge >= radius || road.Edge >= radius) {
                    continue;
                }

                Vector2 toCenter = new(radius - street.Edge, radius - road.Edge);
                float found = radius - toCenter.magnitude;
                if (found < edge) {
                    edge = found;
                    up = (street.Out * toCenter.x + road.Out * toCenter.y).normalized.y;
                }
            }

            return (edge, up);
        }

        private Color32 GetAsphalt(Nearest road) {
            if (IsOnZebra(road) || IsAtStopLine(road)) {
                return Marking;
            }

            bool isDash = road.Aside < DashWidth && Mathf.Repeat(road.Along, DashStep) < DashLength && _dashes.Contains((road.Road, Mathf.FloorToInt(road.Along / DashStep)));
            return isDash ? Marking : GetWornAsphalt(road);
        }

        // Поперёк своей половины улицы, а перед ней осевая сплошная
        private bool IsAtStopLine(Nearest road) {
            const float thickness = 0.8f, margin = 0.6f, solid = 22f;
            if (road.Edge > -margin || !_stopLines.TryGetValue(road.Road, out List<(float along, int heading)> lines)) {
                return false;
            }

            foreach ((float along, int heading) in lines) {
                float before = (along - road.Along) * heading;
                // Едут по правой стороне
                if (before >= 0f && before < (road.Side * heading < 0f && road.Aside > DashWidth ? thickness : road.Aside < DashWidth ? solid : 0f)) {
                    return true;
                }
            }

            return false;
        }

        // Полосы вдоль движения, у бордюра просвет
        private bool IsOnZebra(Nearest road) {
            const float step = 2f, stripe = 0.8f, margin = 0.4f;
            if (road.Edge > -margin || !_zebras.TryGetValue(road.Road, out List<float> places)) {
                return false;
            }

            foreach (float place in places) {
                if (Mathf.Abs(place - road.Along) < ZebraPlanner.Width / 2f) {
                    return Mathf.Repeat(road.Side * road.Aside + stripe / 2f, step) < stripe;
                }
            }

            return false;
        }

        // Улица упёрлась в середину другой: за перекрёстком её тротуары не огибают конец дугой по чужому газону
        private void FindTees() {
            const float joint = 2.5f, middle = 5f;
            for (int i = 0; i < _plan.Roads.Count; i++) {
                List<Vector2> points = _plan.Roads[i].Points;
                foreach (bool isEnd in new[] { false, true }) {
                    Vector2 end = isEnd ? points[^1] : points[0];
                    if (_plan.Roads[i].HasSidewalks && _plan.Roads.Any(r => r != _plan.Roads[i] && r.HasSidewalks && CityCurve.GetNearest(r.Points, end) is var (distance, along) && distance < joint && along > middle && along < CityCurve.GetLength(r.Points) - middle)) {
                        _tees.Add((i, isEnd));
                    }
                }
            }
        }

        // Край асфальта у съезда обкрошен, а колёса выносят на него землю
        private static Color32 GetDirtOnAsphalt(Vector2 point, Nearest dirt, float depth, NearRoads ground, float? drivePart) {
            // Проезд просто обрывается, и край у него ломаный. Край улицы машины с грунтовки обкусывают
            float broken = drivePart is { } part ? (24f * GetNoise(point, 1.3f) - 4f + 5f * GetNoise(point, 3.9f)) * part : 2f + 34f * Mathf.Max(0f, GetNoise(point, 0.7f) - 0.4f) + 5f * GetNoise(point, 3.9f);
            if (depth < Pixel * broken) {
                return GetDirtRoad(point, dirt, ground, true);
            }

            float rough = (GetNoise(point, 4.7f) - 0.5f) * 0.5f, length = 0.9f + 1.2f * GetNoise(point, 0.9f);
            bool isTrack = Mathf.Abs(dirt.Aside - RutDistance) + rough < RutWidth * (1f - 0.6f * depth / length);
            return isTrack && depth < length && GetNoise(point, 3.7f) > 0.3f + 0.25f * depth / length ? DirtOnAsphalt : default;
        }

        // Прямоугольные заплатки вдоль дороги
        private Color32 GetWornAsphalt(Nearest road) {
            if (_patches.TryGetValue((road.Road, Mathf.FloorToInt(road.Along / PatchStep)), out Rect patch)) {
                float side = road.Side * road.Aside;
                float toEdge = Mathf.Min(Mathf.Min(road.Along - patch.xMin, patch.xMax - road.Along), Mathf.Min(side - patch.yMin, patch.yMax - side));
                if (toEdge > 0f) {
                    return toEdge < Pixel * 1.5f ? PatchEdge : Patches[(int)(GetHash(Mathf.FloorToInt((road.Along + road.Line.Skipped) / PatchStep), road.Line.Pattern, 6) * Patches.Length)];
                }
            }

            return IsAsphaltCrack(road) ? PatchEdge : Asphalt;
        }

        // Местами асфальт выгорел, местами темнее: пятна крупные, в несколько метров
        private static Color32 GetFaded(Vector2 point) {
            const float faded = 0.59f, dark = 0.38f, ragged = 0.12f;
            point = Snap(point);
            float age = GetNoise(point, 0.05f);
            // Рваный край нужен только у самой границы пятна
            if (Mathf.Abs(age - faded) < ragged || Mathf.Abs(age - dark) < ragged) {
                age += 0.16f * (GetNoise(point, 0.7f) - 0.5f) + 0.05f * (GetNoise(point, 4.7f) - 0.5f);
            }

            return age > faded ? AsphaltFaded : age < dark ? AsphaltDark : Asphalt;
        }

        private static bool IsAsphalt(Color32 color) {
            if (color.Equals(Asphalt) || color.Equals(PatchEdge)) {
                return true;
            }

            foreach (Color32 patch in Patches) {
                if (color.Equals(patch)) {
                    return true;
                }
            }

            return false;
        }

        // Ломаная трещина поперёк или наискось, у части короткое ответвление
        private bool IsAsphaltCrack(Nearest road) {
            // Дальше вдоль дороги трещина не тянется
            const float maxReach = 6f;
            float side = road.Side * road.Aside;
            int middle = Mathf.FloorToInt(road.Along / CrackStep);
            Crack[] cracks = _cracks[road.Road];
            for (int part = middle - 1; part <= middle + 1; part++) {
                bool isKnown = part >= -CrackMargin && part < cracks.Length - CrackMargin;
                if (isKnown && Mathf.Abs(road.Along - cracks[part + CrackMargin].Start) > maxReach) {
                    continue;
                }

                Crack crack = isKnown ? cracks[part + CrackMargin] : GetCrack(part, road.Line);
                if (Mathf.Abs(road.Along - crack.Start) > maxReach) {
                    continue;
                }

                if (IsOnCrack(road.Along - crack.Start, side - crack.From, crack.Length, crack.Slope, crack.Seed)) {
                    return true;
                }

                if (crack.HasBranch && IsOnCrack(road.Along - crack.BranchStart, side - crack.From - crack.Branch, crack.Length * 0.3f, crack.Slope > 0f ? -1.1f : 1.1f, crack.Seed + 7)) {
                    return true;
                }
            }

            return false;
        }

        private void FindCracks() {
            _cracks = new Crack[_plan.Roads.Count][];
            for (int road = 0; road < _cracks.Length; road++) {
                RoadLine line = _plan.Roads[road];
                _cracks[road] = new Crack[Mathf.CeilToInt(CityCurve.GetLength(line.Points) / CrackStep) + 2 * CrackMargin];
                for (int i = 0; i < _cracks[road].Length; i++) {
                    _cracks[road][i] = GetCrack(i - CrackMargin, line);
                }
            }
        }

        private static Crack GetCrack(int part, RoadLine line) {
            const int salt = 10;
            float half = line.Width / 2f;
            int number = part + Mathf.RoundToInt(line.Skipped / CrackStep);
            float Hash(int kind) => GetHash(number, line.Pattern, salt + kind);
            Crack crack = new() { Seed = number * 31 + line.Pattern, HasBranch = Hash(6) < 0.45f, Length = Mathf.Lerp(2f, 5f, Hash(0)), Slope = Mathf.Lerp(-0.9f, 0.9f, Hash(1)) };
            crack.Start = (part + Mathf.Lerp(0.1f, 0.9f, Hash(4))) * CrackStep;
            // Половина трещин идёт от бордюра
            crack.From = Hash(2) < 0.5f ? Hash(3) < 0.5f ? -half : half - crack.Length : Mathf.Lerp(-half, half - crack.Length, Hash(3));
            crack.Branch = crack.Length * Mathf.Lerp(0.3f, 0.6f, Hash(5));
            crack.BranchStart = crack.Start + crack.Branch * crack.Slope + GetKink(crack.Branch, crack.Seed);
            return crack;
        }

        // across — вдоль трещины, along — поперёк неё
        internal static bool IsOnCrack(float along, float across, float length, float slope, int seed) {
            // Излом уводит трещину не дальше чем на это
            const float farthest = 0.24f;
            if (across < 0f || across > length || Mathf.Abs(along - across * slope) > farthest) {
                return false;
            }

            float next = across + Pixel, line = across * slope + GetKink(across, seed);
            float tilt = (next * slope + GetKink(next, seed) - line) / Pixel;
            return Mathf.Abs(along - line) < Pixel * 0.55f * Mathf.Sqrt(1f + tilt * tilt);
        }

        // Излом каждые десять пикселей. В начале трещины ноль, чтобы ответвление от неё не отрывалось
        private static float GetKink(float across, int seed) {
            int knot = Mathf.FloorToInt(across / CrackKink);
            return Mathf.Lerp(GetKnot(knot, seed), GetKnot(knot + 1, seed), across / CrackKink - knot);
        }

        private static float GetKnot(int number, int seed) => number == 0 ? 0f : (GetHash(number, seed, 5) - 0.5f) * 0.36f;

        internal static float GetHash(int part, int road, int salt) {
            uint hash = (uint)(part * 73856093 ^ road * 19349663 ^ salt * 83492791);
            hash = (hash ^ hash >> 13) * 1274126177;
            return ((hash ^ hash >> 16) & 0xffff) / 65536f;
        }

        // Грунтовая улица частного сектора: укатанные колеи, а между ними местами растёт трава
        private static Color32 GetDirtRoad(Vector2 point, Nearest road, NearRoads roads, bool isWorn) {
            float wobble = (GetNoise(point, 0.35f) - 0.5f) * 0.9f;
            float fromRut = float.MaxValue;
            for (int i = 0; i < roads.Count; i++) {
                Nearest other = roads[i];
                isWorn |= other.Line.IsYard && other.Edge < 0f;
                if (other.Line.IsPaved || other.Line.IsYard) {
                    continue;
                }

                isWorn |= other.Road != road.Road && other.Edge < 1f;
                // К тупику колея сужается, у двух полос на разной длине
                const float fade = 5f;
                float narrowed = RutWidth * Mathf.Clamp01(1.2f - (other.ToDeadEnd + (other.Side > 0f ? 1.2f : 0f)) / fade + (GetNoise(point, 1.7f) - 0.5f) * 0.5f);
                bool isLost = other.ToDeadEnd < 0.5f;
                if (other.Edge < 0f && !isLost && !other.IsBeyond) {
                    fromRut = Mathf.Min(fromRut, Mathf.Abs(other.Aside + other.Side * wobble - RutDistance) + narrowed);
                }
            }

            float rough = (GetNoise(point, 4.7f) - 0.5f) * 0.35f;
            if (fromRut + rough < RutWidth) {
                return fromRut + rough < RutWidth - 0.3f && GetNoise(point, 2.1f) > 0.45f ? RutLight : Rut;
            }

            bool isMiddle = road.Aside < RutDistance - RutWidth;
            return isMiddle && !isWorn && GetNoise(point, 0.9f) + rough > 0.52f ? default : road.IsBeyond || road.Line.IsYard ? GetDirt(point.x, point.y) : GetDirt(road.Along, road.Side * road.Aside);
        }

        // Протоптанная земля к крыльцу: посередине светлее, а на край наползает трава
        private static Color32 GetTrail(Vector2 point, Segment[] trails) {
            const float grassy = 0.3f;
            // От края тропы, внутри меньше нуля
            float edge = float.MaxValue;
            foreach (Segment trail in trails) {
                edge = Mathf.Min(edge, GetDistance(trail, point) - trail.TrailWidth);
            }

            // Так далеко от тропы края не бывает
            if (edge > 1f) {
                return default;
            }

            float rough = 0.25f * (GetNoise(point, 4.7f) - 0.5f);
            // Где ходят меньше, тропа сужается, но до конца не зарастает
            float grown = GetNoise(point, 0.11f), width = RaggedShoulder * (GetNoise(point, 0.7f) - 0.5f) * 1.6f + rough - 0.6f * Mathf.Clamp01(grown * 2.2f - 0.9f);
            if (edge > width || edge > width - grassy && GetNoise(point, 4.1f) > 0.6f) {
                return default;
            }

            if (edge + rough * 1.6f < TreadWidth - TrailLine.Narrow + 0.3f * (GetNoise(point, 1.1f) - 0.5f)) {
                return GetNoise(point, 2.1f) > 0.6f ? RutLight : Rut;
            }

            // Пятна не зависят от направления, иначе на развилке виден шов
            return GetDirt(point.x, point.y);
        }

        // Проплешины: в середине голая земля, к краю она распадается на пятна в траве
        private static Color32 GetWorn(Vector2 point, List<WornGround> worn) {
            const float bare = 0.62f, patchy = 0.3f;
            float depth = 0f;
            foreach (WornGround ground in worn) {
                depth = Mathf.Max(depth, ground.GetDepth(point));
            }

            if (depth <= 0f) {
                return default;
            }

            float value = Mathf.Min(depth * 1.3f, depth > 1f ? 1.2f : 0.85f) + (GetNoise(point, 0.23f) - 0.5f) * 0.9f + (GetNoise(point, 0.9f) - 0.5f) * 0.45f + (GetNoise(point, 4.7f) - 0.5f) * 0.12f;
            if (value > bare) {
                return GetNoise(point, 0.6f) + (GetNoise(point, 4.7f) - 0.5f) * 0.25f > 0.8f ? Dirt[1] : GetDirt(point.x * 0.7f, point.y * 0.5f);
            }

            return value > patchy && GetNoise(point, 2.9f) < (value - patchy) / (bare - patchy) * 0.75f ? GetDirt(point.x * 0.7f, point.y * 0.5f) : default;
        }

        // Почти ровный тон с редкими пятнами, вытянутыми по ходу дороги
        private static Color32 GetDirt(float along, float side) {
            float tone = Mathf.PerlinNoise(along * 1.5f + 500f, side * 3.4f + 500f);
            return Dirt[tone > 0.8f ? 1 : tone < 0.24f ? 2 : 0];
        }

        private Color32 GetKerb(Vector2 point, Nearest road, float edge, float up, Segment[] near, Nearest spare) {
            float face = KerbFaceHeight * Mathf.Max(0f, up);
            if (edge < Pixel) {
                return KerbLine;
            }

            edge -= Pixel;
            bool isJoint = edge < face + KerbWidth && IsJoint(point, road, up, near, spare);
            if (edge < face) {
                return isJoint ? KerbLine : KerbFace;
            }

            edge -= face;
            if (edge < KerbWidth) {
                // Свет падает сверху
                bool isUpperEdge = up < 0f ? edge < Pixel : edge > KerbWidth - Pixel;
                return isJoint ? KerbLine : isUpperEdge ? KerbLight : Kerb;
            }

            return edge < KerbWidth + Pixel ? KerbLine : default;
        }

        // Стык там, где сменился номер камня: на изломах дороги расстояние вдоль неё прыгает
        private bool IsJoint(Vector2 point, Nearest road, float up, Segment[] near, Nearest spare) {
            Vector2 step = Mathf.Abs(up) > 0.7f ? Vector2.right * Pixel : Vector2.up * Pixel;
            int before = GetStone(point - step, road.Road, near, spare), after = GetStone(point + step, road.Road, near, spare);
            return before != Mathf.FloorToInt(road.Stone) || _missingStones.Contains((road.Road, after, road.Side));
        }

        private static int GetStone(Vector2 point, int road, Segment[] near, Nearest spare) {
            bool isFound = false;
            float stone = 0f, edge = 0f, over = 0f;
            foreach (Segment segment in near) {
                if (segment.Road != road) {
                    continue;
                }

                Measure(segment, point, spare);
                if (!isFound || IsCloser(spare.Edge, spare.Over, edge, over)) {
                    (isFound, stone, edge, over) = (true, spare.Stone, spare.Edge, spare.Over);
                }
            }

            return Mathf.FloorToInt(stone);
        }

        // Укатанная земля: край рваный, у асфальта она расходится раструбом
        private static bool IsOnShoulder(Vector2 point, Nearest dirt, float toAsphalt) {
            const float widest = RoadLine.ShoulderWidth + FlareWidth + 2f * RaggedShoulder;
            if (dirt.Edge < -RaggedDirt || dirt.Edge > widest) {
                return dirt.Edge < 0f;
            }

            float flare = FlareWidth * Mathf.SmoothStep(1f, 0f, toAsphalt / FlareLength);
            // Приведение не лишнее: Mono считает выражение с двойной точностью, и край сдвинулся бы на пиксель
            return dirt.Edge < (float)(RoadLine.ShoulderWidth + flare + RaggedShoulder * (GetNoise(point, 0.8f) - 0.5f) * 2f + 0.25f * (GetNoise(point, 4.7f) - 0.5f));
        }

        private static bool IsNearerOther(Nearest road, NearRoads roads) {
            for (int i = 0; i < roads.Count; i++) {
                Nearest other = roads[i];
                if (other.Line.HasSidewalks && other.Edge < road.Edge - Pixel && Vector2.Dot(other.Out, road.Out) > 0.3f) {
                    return true;
                }
            }

            return false;
        }

        private Color32 GetSidewalk(float toAsphalt, NearRoads roads) {
            float inside = 0f;
            Nearest closest = null;
            for (int i = 0; i < roads.Count; i++) {
                Nearest road = roads[i];
                // Конец улицы, упёршейся в другую, за неё не заходит
                if (road.Line.HasSidewalks && !(road.IsBeyond && (_tees.Contains((road.Road, road.Along > 1f)) || IsNearerOther(road, roads)))) {
                    // Без газона внутренний край тротуара скрыт под бордюром
                    float across = road.Edge - road.Line.Lawn;
                    float found = Mathf.Min(across + (road.Line.Lawn < 1f ? 1f : 0f), road.Line.Sidewalk - across);
                    if (found > inside) {
                        inside = found;
                        closest = road;
                    }
                }
            }

            if (inside <= 0f || toAsphalt < 0f) {
                return default;
            }

            return inside < Pixel || IsPavementCrack(closest) ? PavementLine : inside < 5f * Pixel ? Kerb : Pavement;
        }

        // Трещина поперёк тротуара, каждая третья не доходит до второго края
        private static bool IsPavementCrack(Nearest road) {
            const int salt = 30;
            // Наклон и излом уводят трещину вдоль тротуара не дальше чем на это
            float reach = road.Line.Sidewalk * 0.25f + 0.3f;
            int middle = Mathf.FloorToInt(road.Along / PavementCrackStep), sideNumber = road.Line.Pattern * 2 + (road.Side > 0f ? 1 : 0);
            int shift = Mathf.RoundToInt(road.Line.Skipped / PavementCrackStep);
            for (int part = middle - 1; part <= middle + 1; part++) {
                float start = (part + GetHash(part + shift, sideNumber, salt) * 0.7f) * PavementCrackStep;
                if (Mathf.Abs(road.Along - start) > reach) {
                    continue;
                }

                float length = GetHash(part + shift, sideNumber, salt + 1) < 0.33f ? road.Line.Sidewalk * 0.6f : road.Line.Sidewalk;
                float slope = (GetHash(part + shift, sideNumber, salt + 2) - 0.5f) * 0.5f;
                if (IsOnCrack(road.Along - start, road.Edge - road.Line.Lawn, length, slope, (part + shift) * 31 + sideNumber + 500)) {
                    return true;
                }
            }

            return false;
        }

        // Крупный пиксель, как на остальной земле: точку для узора сначала сдвигают на его середину
        internal static float GetNoise(Vector2 snapped, float scale) => Mathf.PerlinNoise(snapped.x * scale + 500f, snapped.y * scale + 500f);

        internal static Vector2 Snap(Vector2 point) {
            const float step = 2f * Pixel;
            // Целая часть вниз и для точек левее и ниже нуля
            float x = point.x / step, y = point.y / step;
            int left = (int)x, bottom = (int)y;
            left -= left > x ? 1 : 0;
            bottom -= bottom > y ? 1 : 0;
            return new Vector2((left + 0.5f) * step, (bottom + 0.5f) * step);
        }

        // В клетке, где много асфальта, один лист вышел бы выше, чем умеет видеокарта, поэтому листов бывает несколько
        private static Sprite[] CreateSprites(Color32[][] pictures, int pixelsPerCell, Vector2 pivot) {
            const int maxHeight = 8192;
            int onSheet = maxHeight / (pixelsPerCell * Block + 2 * Padding) * SlotsInRow;
            List<Sprite> sprites = new(pictures.Length);
            for (int from = 0; from < pictures.Length; from += onSheet) {
                sprites.AddRange(CreateSheet(pictures[from..Mathf.Min(from + onSheet, pictures.Length)], pixelsPerCell, pivot));
            }

            return sprites.ToArray();
        }

        private static IEnumerable<Sprite> CreateSheet(Color32[][] pictures, int pixelsPerCell, Vector2 pivot) {
            int size = pixelsPerCell * Block, slot = size + 2 * Padding, rows = Mathf.Max(1, Mathf.CeilToInt(pictures.Length / (float)SlotsInRow)), width = SlotsInRow * slot;
            Color32[] atlas = new Color32[width * rows * slot];
            Parallel.For(0, pictures.Length, i => {
                int left = i % SlotsInRow * slot, bottom = i / SlotsInRow * slot;
                // Крайние пиксели повторяются вокруг, иначе в щели между тайлами видно соседа по листу
                for (int y = 0; y < slot; y++) {
                    for (int x = 0; x < slot; x++) {
                        int fromX = Mathf.Clamp(x - Padding, 0, size - 1), fromY = Mathf.Clamp(y - Padding, 0, size - 1);
                        atlas[(bottom + y) * width + left + x] = pictures[i][fromY * size + fromX];
                    }
                }
            });
            Texture2D texture = new(width, rows * slot, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            texture.SetPixels32(atlas);
            texture.Apply(false, true);
            // Без контура для физики: он не нужен, а считается дольше всего остального
            return Enumerable.Range(0, pictures.Length).Select(i => Sprite.Create(texture, new Rect(i % SlotsInRow * slot + Padding, i / SlotsInRow * slot + Padding, size, size), pivot, pixelsPerCell, 0, SpriteMeshType.FullRect, Vector4.zero, false));
        }
    }
}
