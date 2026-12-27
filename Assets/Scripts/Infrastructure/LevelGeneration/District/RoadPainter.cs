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
        private static readonly Color32 Patch = new(72, 74, 76, 255), PatchEdge = new(62, 64, 66, 255);
        private static readonly Color32 Pavement = new(108, 108, 107, 255), Kerb = new(132, 131, 128, 255), KerbLight = new(150, 149, 145, 255), KerbLine = new(58, 58, 59, 255), PavementLine = new(88, 90, 80, 255), KerbFace = new(94, 93, 92, 255);
        private static readonly Color32 Rut = new(134, 123, 90, 255), RutLight = new(144, 133, 99, 255), DirtOnAsphalt = new(100, 97, 86, 255);
        private static readonly Color32[] Dirt = { new(110, 103, 72, 255), new(122, 112, 80, 255), new(101, 97, 66, 255) };

        // Бордюр шириной в одиннадцать пикселей, а с той стороны, что обращена к нам, виден ещё и его бок
        private const float KerbWidth = 11f * Pixel, KerbFaceHeight = 7f * Pixel;
        private const float DashStep = 6f, DashLength = 3.2f, DashWidth = 0.18f;
        private const float RaggedShoulder = 0.45f;

        private const float PatchStep = 9f, PatchChance = 0.3f;

        // Одна трещина на столько клеток дороги и тротуара, один скол кромки
        private const float CrackStep = 10f, PavementCrackStep = 8f, ChipStep = 11f, CrackKink = 0.3f;

        // Протоптанная середина дорожки, половина ширины
        private const float TreadWidth = 0.5f;

        // Перед асфальтом грунтовка шире: машины срезают углы
        private const float FlareWidth = 1.5f, FlareLength = 3f;

        // Машина ездит посередине
        private const float RutDistance = 1.7f, RutWidth = 0.75f;

        private readonly DistrictPlan _plan;
        private readonly List<Segment> _segments = new();

        // Номера штрихов разметки, которые не попали на перекрёсток
        private readonly HashSet<(int road, int dash)> _dashes = new();

        // Заплатки, которые целиком лежат на прямом куске своей дороги. Середина считается вдоль и поперёк дороги
        private readonly Dictionary<(int road, int part), Rect> _patches = new();

        // Бордюрные камни, на месте которых к асфальту подходит грунтовка
        private readonly HashSet<(int road, int stone, float side)> _missingStones = new();

        private struct Segment {
            public int Road;
            public RoadLine Line;
            public Vector2 From, Along;
            public float Length, Start;

            // У тропы половина ширины, у дороги ноль
            public float TrailWidth;

            // Проезд у дома здесь кончается прямым краем, а не полукругом
            public bool IsStraightStart, IsStraightEnd;

            public bool IsFirst, IsLast;

            // Колея на этих концах дороги теряется в накатанной земле
            public bool IsStartLost, IsEndLost;
            public float Total;

            // Тангенсы половин поворота на концах и длина пройденного края справа и слева
            public float StartTurn, EndTurn, RightStart, LeftStart;
        }

        private struct Nearest {
            public int Road;
            public RoadLine Line;

            // Расстояние от края асфальта, внутри дороги меньше нуля
            public float Edge, Along, Aside, Up;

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

        public RoadPainter(DistrictPlan plan) {
            _plan = plan;
        }

        public void Paint(Tilemap tilemap) {
            FindSegments();
            FindDashes();
            FindPatches();
            FindMissingStones();
            FindMissingDriveStones();
            HashSet<Vector2Int> touched = new(_plan.RoadCells);
            foreach (Vector2Int cell in _plan.Paths) {
                touched.UnionWith(new RectInt(cell - Vector2Int.one, Vector2Int.one * 3).GetCells().Where(_plan.Area.Contains));
            }

            HashSet<Vector2Int> houses = new(_plan.Houses.SelectMany(h => h.Plan.GetBlocks().SelectMany(b => new RectInt(b.position + h.Position, b.size).GetCells())));
            foreach (WornGround worn in _plan.Worn) {
                Vector2 reach = Vector2.one * worn.Radius;
                RectInt area = new() { min = Vector2Int.FloorToInt(Vector2.Min(worn.From, worn.To) - reach), max = Vector2Int.CeilToInt(Vector2.Max(worn.From, worn.To) + reach) };
                area.ClampToBounds(_plan.Area);
                touched.UnionWith(area.GetCells().Where(c => worn.GetDepth(c) > WornGround.Reach && !houses.Contains(c)));
            }

            Vector2Int[] cells = touched.ToArray();
            Color32[][] pictures = new Color32[cells.Length][];
            Parallel.For(0, cells.Length, i => pictures[i] = PaintCell(cells[i]));

            foreach (int size in new[] { Pixels, WornPixels }) {
                SetTiles(tilemap, cells, pictures, size);
            }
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
                    if (_plan.Roads.All(r => r == line || new[] { from, to }.All(p => CityCurve.GetNearest(r.Points, p).distance > r.Width / 2f + gap))) {
                        _dashes.Add((road, dash));
                    }
                }
            }
        }

        private void FindPatches() {
            for (int road = 0; road < _plan.Roads.Count; road++) {
                RoadLine line = _plan.Roads[road];
                int count = line.IsPaved ? Mathf.CeilToInt(CityCurve.GetLength(line.Points) / PatchStep) : 0;
                for (int part = 0; part < count; part++) {
                    if (GetHash(part, road, 0) >= PatchChance) {
                        continue;
                    }

                    float length = 1.5f + 3f * GetHash(part, road, 1), width = 1f + 1.5f * GetHash(part, road, 2);
                    float middle = (GetHash(part, road, 3) - 0.5f) * (line.Width - width - 1f), start = (part + GetHash(part, road, 4)) * PatchStep - GetHash(part, road, 4) * length;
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
            List<Segment> paved = _segments.Where(s => s.Line is { IsPaved: true } && GetDistance(s, center) < s.Line.Width + patch.width).ToList();
            List<Nearest> found = new();
            for (int i = 0; i <= steps; i++) {
                float along = Mathf.Lerp(patch.xMin - margin, patch.xMax + margin, i / (float)steps);
                (Vector2 point, Vector2 direction) = CityCurve.GetPoint(line.Points, along);
                foreach (float side in new[] { patch.yMin - margin, patch.center.y, patch.yMax + margin }) {
                    FindRoads(point + Vector2.Perpendicular(direction) * side, paved, found);
                    if (FindClosest(found, true) is not { } nearest || nearest.Road != road || Mathf.Abs(nearest.Along - along) > tolerance || Mathf.Abs(nearest.Side * nearest.Aside - side) > tolerance) {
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
                int count = line.IsPaved && !line.IsDrive ? Mathf.CeilToInt(CityCurve.GetLength(line.Points)) : 0;
                for (int stone = 0; stone < count; stone++) {
                    (Vector2 point, Vector2 direction) = CityCurve.GetPoint(line.Points, stone + 0.5f);
                    foreach (float side in new[] { -1f, 1f }) {
                        Vector2 place = point + Vector2.Perpendicular(direction) * side * line.Width / 2f;
                        if (_plan.Roads.Any(r => !r.IsPaved && CityCurve.GetNearest(r.Points, place).distance < r.Width / 2f + RoadLine.ShoulderWidth + FlareWidth)) {
                            _missingStones.Add((road, stone, side));
                        }
                    }
                }
            }
        }

        private void FindMissingDriveStones() {
            const float step = 0.1f;
            foreach (Segment segment in _segments.Where(s => s.Line is { IsDrive: true })) {
                float half = segment.Line.Width / 2f, before = segment.IsStraightStart ? half : 0f, after = segment.IsStraightEnd ? half : 0f;
                for (float along = -before; along <= segment.Length + after; along += step) {
                    foreach (float side in new[] { -1f, 1f }) {
                        Vector2 place = segment.From + segment.Along * along + Vector2.Perpendicular(segment.Along) * side * half;
                        if (_plan.Roads.Any(r => !r.IsPaved && CityCurve.GetNearest(r.Points, place).distance < r.Width / 2f + RoadLine.ShoulderWidth + FlareWidth)) {
                            Nearest found = Measure(segment, place);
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
            const float step = 0.25f, toRoadEnd = 4f, maxTrim = 14f, maxGap = 3f;
            Vector2 tip = points[^1];
            if (_plan.Roads.Any(r => r.IsPaved && CityCurve.GetNearest(r.Points, tip).distance < r.Reach + maxGap)) {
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
                List<Vector2> trail = line.Points;
                float start = 0f;
                for (int i = 1; i < trail.Count; i++) {
                    Vector2 along = trail[i] - trail[i - 1];
                    _segments.Add(new Segment { From = trail[i - 1], Along = along.normalized, Length = along.magnitude, Start = start, TrailWidth = line.HalfWidth });
                    start += along.magnitude;
                }
            }
        }

        // null — в клетке ничего не видно
        private Color32[] PaintCell(Vector2Int cell) {
            const float half = 0.75f;
            List<Segment> near = new(), trails = new();
            foreach (Segment segment in _segments) {
                bool isTrail = segment.Line == null;
                if (GetDistance(segment, cell) < (isTrail ? segment.TrailWidth : segment.Line.Reach + FlareWidth) + half + RaggedShoulder) {
                    (isTrail ? trails : near).Add(segment);
                }
            }

            // Без асфальта рядом вся клетка нарисована крупными пикселями земли
            Color32[] ragged = PaintWorn(cell);
            List<WornGround> trodden = _plan.Worn.Where(w => w.IsTrodden && w.GetDepth(cell) > -0.3f).ToList();
            int size = near.Any(s => s.Line.IsPaved) ? Pixels : WornPixels, step = Pixels / size;
            if (near.Count == 0 && trails.Count == 0) {
                return ragged;
            }

            float pixel = 1f / size;
            Color32[] pixels = new Color32[size * size];
            List<Nearest> roads = new(), ground = new();
            bool isEmpty = true;
            for (int y = 0; y < size; y++) {
                for (int x = 0; x < size; x++) {
                    Vector2 point = cell + new Vector2((x + 0.5f) * pixel - 0.5f, (y + 0.5f) * pixel - 0.5f);
                    Color32 color = near.Count > 0 ? GetColor(point, near, roads, ground) : default;
                    // На площадке у подъездов колея теряется
                    if ((color.Equals(Rut) || color.Equals(RutLight)) && GetTrodden(Snap(point), trodden) > 0f) {
                        color = GetDirt(point.x * 0.7f, point.y * 0.5f);
                    }

                    if (color.a == 0) {
                        color = GetTrail(Snap(point), trails, GetTrodden(Snap(point), trodden));
                    }

                    if (color.a == 0 && ragged != null) {
                        color = ragged[y * step / 2 * WornPixels + x * step / 2];
                    }

                    isEmpty &= color.a == 0;
                    pixels[y * size + x] = color;
                }
            }

            return isEmpty ? null : pixels;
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

        private static Nearest Measure(Segment segment, Vector2 point) {
            Vector2 offset = point - segment.From;
            float half = segment.Line.Width / 2f, along = Vector2.Dot(offset, segment.Along), part = Mathf.Clamp(along, 0f, segment.Length);
            float across = segment.Along.x * offset.y - segment.Along.y * offset.x;
            Vector2 aside = offset - segment.Along * part;
            float distance = aside.magnitude;
            Nearest found = new() {
                Road = segment.Road, Line = segment.Line, Edge = distance - half, Along = segment.Start + part, Aside = distance, Up = distance > 0f ? aside.y / distance : 0f, Side = across > 0f ? 1f : -1f, Over = Mathf.Abs(along - part), ToDeadEnd = Mathf.Min(segment.IsStartLost ? segment.Start + part : float.MaxValue, segment.IsEndLost ? segment.Total - segment.Start - part : float.MaxValue), IsBeyond = segment.IsFirst && along < 0f || segment.IsLast && along > segment.Length
            };
            float startCut = segment.StartTurn * half * found.Side, endCut = segment.EndTurn * half * found.Side;
            found.Stone = (across > 0f ? segment.LeftStart : segment.RightStart) + Mathf.Clamp(along, startCut, segment.Length - endCut) - startCut;
            if (along < 0f && segment.IsStraightStart || along > segment.Length && segment.IsStraightEnd) {
                // Углы чуть скруглены
                const float corner = 1.2f;
                Vector2 beyond = new(Mathf.Abs(across) - half + corner, Mathf.Abs(along - part) - half + corner), outside = Vector2.Max(beyond, Vector2.zero);
                found.Edge = outside.magnitude + Mathf.Min(0f, Mathf.Max(beyond.x, beyond.y)) - corner;
                Vector2 normal = outside.sqrMagnitude > 0f ? outside.normalized : beyond.x > beyond.y ? Vector2.right : Vector2.up;
                Vector2 end = segment.Along * Mathf.Sign(along - part), side = Vector2.Perpendicular(segment.Along) * Mathf.Sign(across);
                found.Up = side.y * normal.x + end.y * normal.y;
                // Камни идут вдоль края: по боку до угла, по дуге угла и по торцу
                float straight = half - corner;
                float walked = normal.y == 0f ? Mathf.Abs(along - part) : straight + Mathf.Atan2(normal.y, normal.x) * corner + (normal.x > 0f ? 0f : straight - Mathf.Abs(across));
                found.Along = segment.Start + part + Mathf.Sign(along - part) * walked;
                found.Stone += Mathf.Sign(along - part) * walked;
            }

            return found;
        }

        // На внешней стороне поворота оба отрезка одинаково близко, делим её пополам
        private static bool IsCloser(Nearest found, Nearest best) {
            const float same = 0.0001f;
            return found.Edge < best.Edge - same || found.Edge < best.Edge + same && found.Over < best.Over;
        }

        private static void FindRoads(Vector2 point, List<Segment> near, List<Nearest> roads) {
            roads.Clear();
            foreach (Segment segment in near) {
                Nearest found = Measure(segment, point);
                int index = roads.Count - 1;
                while (index >= 0 && roads[index].Road != segment.Road) {
                    index--;
                }

                if (index < 0) {
                    roads.Add(found);
                } else if (IsCloser(found, roads[index])) {
                    roads[index] = found;
                }
            }
        }

        private Color32 GetColor(Vector2 point, List<Segment> near, List<Nearest> roads, List<Nearest> ground) {
            FindRoads(point, near, roads);
            // У земли край крупнее, чем у асфальта: пиксель вдвое больше
            Vector2 snapped = Snap(point);
            FindRoads(snapped, near, ground);
            Nearest? paved = FindClosest(roads, true), dirt = FindClosest(ground, false);
            float toAsphalt = FindClosest(ground, true)?.Edge ?? float.MaxValue;
            if (paved is { } street) {
                // Торец проезда выходит на грунтовку без бордюра
                bool isOpening = _missingStones.Contains((street.Road, Mathf.FloorToInt(street.Stone), street.Side));
                if (street.Edge < 0f) {
                    bool isDriveEnd = street.Line.IsDrive && dirt is { Edge: < RoadLine.ShoulderWidth + FlareWidth };
                    return dirt != null && (isOpening || isDriveEnd) && GetDirtOnAsphalt(snapped, dirt.Value, -toAsphalt, ground, street.Line.IsDrive ? isOpening ? Mathf.Clamp01(GetTongueWidth(snapped, street) * 2f) : 1f : null) is { a: > 0 } spread ? spread : GetAsphalt(street);
                }

                Color32 kerb = GetKerb(point, street, near);
                if (kerb.a > 0) {
                    isOpening |= street.Line.IsDrive && dirt is { Edge: < RoadLine.ShoulderWidth };
                    // Земля подходит к торцу последнего камня
                    if (isOpening && street.Line.IsDrive && dirt is { } side && side.Edge >= GetShoulderWidth(snapped, toAsphalt) && street.Edge > GetTongueWidth(snapped, street)) {
                        return default;
                    }

                    return !isOpening ? kerb : dirt != null ? GetDirtRoad(snapped, dirt.Value, ground, true) : default;
                }
            }

            if (dirt is { } lane && lane.Edge < GetShoulderWidth(snapped, toAsphalt)) {
                return GetDirtRoad(snapped, lane, ground, toAsphalt < 1f);
            }

            return paved != null ? GetSidewalk(paved.Value.Edge, roads) : default;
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

        private static Nearest? FindClosest(List<Nearest> roads, bool isPaved) {
            Nearest? best = null;
            foreach (Nearest road in roads) {
                if (road.Line.IsPaved == isPaved && (best == null || road.Edge < best.Value.Edge)) {
                    best = road;
                }
            }

            return best;
        }

        private Color32 GetAsphalt(Nearest road) {
            bool isDash = road.Aside < DashWidth && Mathf.Repeat(road.Along, DashStep) < DashLength && _dashes.Contains((road.Road, Mathf.FloorToInt(road.Along / DashStep)));
            return isDash ? Marking : GetWornAsphalt(road);
        }

        // Край асфальта у съезда обкрошен, а колёса выносят на него землю
        private static Color32 GetDirtOnAsphalt(Vector2 point, Nearest dirt, float depth, List<Nearest> ground, float? drivePart) {
            // Проезд просто обрывается, и край у него ломаный
            float broken = drivePart is { } part ? (24f * GetNoise(point, 1.3f) - 4f + 5f * GetNoise(point, 3.9f)) * part : 2f + 3f * GetNoise(point, 2.3f);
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
                    return toEdge < Pixel * 1.5f ? PatchEdge : Patch;
                }
            }

            return IsAsphaltCrack(road) ? PatchEdge : Asphalt;
        }

        // Ломаная трещина поперёк или наискось, у части короткое ответвление
        private static bool IsAsphaltCrack(Nearest road) {
            const int salt = 10;
            float side = road.Side * road.Aside, half = road.Line.Width / 2f;
            int middle = Mathf.FloorToInt(road.Along / CrackStep);
            for (int part = middle - 1; part <= middle + 1; part++) {
                float Hash(int number) => GetHash(part, road.Road, salt + number);
                float length = Mathf.Lerp(2f, 5f, Hash(0)), slope = Mathf.Lerp(-0.9f, 0.9f, Hash(1));
                // Половина трещин идёт от бордюра
                float from = Hash(2) < 0.5f ? Hash(3) < 0.5f ? -half : half - length : Mathf.Lerp(-half, half - length, Hash(3));
                float start = (part + Mathf.Lerp(0.1f, 0.9f, Hash(4))) * CrackStep;
                if (IsOnCrack(road.Along - start, side - from, length, slope, part * 31 + road.Road)) {
                    return true;
                }

                float branch = length * Mathf.Lerp(0.3f, 0.6f, Hash(5));
                float branchStart = start + branch * slope + GetKink(branch, part * 31 + road.Road);
                if (Hash(6) < 0.45f && IsOnCrack(road.Along - branchStart, side - from - branch, length * 0.3f, slope > 0f ? -1.1f : 1.1f, part * 31 + road.Road + 7)) {
                    return true;
                }
            }

            return false;
        }

        // across — вдоль трещины, along — поперёк неё
        private static bool IsOnCrack(float along, float across, float length, float slope, int seed) {
            if (across < 0f || across > length) {
                return false;
            }

            float next = across + Pixel, line = across * slope + GetKink(across, seed);
            float tilt = (next * slope + GetKink(next, seed) - line) / Pixel;
            return Mathf.Abs(along - line) < Pixel * 0.55f * Mathf.Sqrt(1f + tilt * tilt);
        }

        // Излом каждые десять пикселей. В начале трещины ноль, чтобы ответвление от неё не отрывалось
        private static float GetKink(float across, int seed) {
            int knot = Mathf.FloorToInt(across / CrackKink);
            float Offset(int number) => number == 0 ? 0f : (GetHash(number, seed, 5) - 0.5f) * 0.36f;
            return Mathf.Lerp(Offset(knot), Offset(knot + 1), across / CrackKink - knot);
        }

        private static float GetHash(int part, int road, int salt) {
            uint hash = (uint)(part * 73856093 ^ road * 19349663 ^ salt * 83492791);
            hash = (hash ^ hash >> 13) * 1274126177;
            return ((hash ^ hash >> 16) & 0xffff) / 65536f;
        }

        // Грунтовая улица частного сектора: укатанные колеи, а между ними местами растёт трава
        private static Color32 GetDirtRoad(Vector2 point, Nearest road, List<Nearest> roads, bool isWorn) {
            float wobble = (GetNoise(point, 0.35f) - 0.5f) * 0.9f;
            float fromRut = float.MaxValue;
            foreach (Nearest other in roads) {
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
        private static Color32 GetTrail(Vector2 point, List<Segment> trails, float trodden) {
            const float grassy = 0.3f, merge = 5f;
            // От края тропы, внутри меньше нуля
            float edge = float.MaxValue;
            foreach (Segment trail in trails) {
                edge = Mathf.Min(edge, GetDistance(trail, point) - trail.TrailWidth);
            }

            float rough = 0.25f * (GetNoise(point, 4.7f) - 0.5f);
            float width = RaggedShoulder * (GetNoise(point, 0.7f) - 0.5f) * 1.6f + rough;
            if (edge > width || edge > width - grassy && GetNoise(point, 4.1f) > 0.6f) {
                return default;
            }

            // На утоптанной площадке тропа сходит на нет
            float lost = Mathf.Max(0f, trodden + 0.15f) * merge * (0.6f + GetNoise(point, 0.8f));
            if (edge + lost + rough * 1.6f < TreadWidth - TrailLine.Narrow + 0.3f * (GetNoise(point, 1.1f) - 0.5f)) {
                return GetNoise(point, 2.1f) > 0.6f ? RutLight : Rut;
            }

            // Пятна не зависят от направления, иначе на развилке виден шов
            return GetDirt(point.x, point.y);
        }

        // Меньше нуля за краем площадки, край неровный
        private static float GetTrodden(Vector2 point, List<WornGround> trodden) {
            float depth = float.MinValue;
            foreach (WornGround ground in trodden) {
                depth = Mathf.Max(depth, ground.GetDepth(point));
            }

            // Край плавный: частый рвал бы в клочья колею, которая идёт вдоль него
            return depth + (GetNoise(point, 0.09f) - 0.5f) * 0.5f;
        }

        // Проплешины: в середине голая земля, к краю она распадается на пятна в траве
        private static Color32 GetWorn(Vector2 point, List<WornGround> worn) {
            const float bare = 0.62f, patchy = 0.3f;
            float depth = 0f;
            foreach (WornGround ground in worn) {
                depth = Mathf.Max(depth, ground.GetDepth(point) * (ground.IsTrodden ? 2f : 1f));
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

        private Color32 GetKerb(Vector2 point, Nearest road, List<Segment> near) {
            float face = KerbFaceHeight * Mathf.Max(0f, road.Up), edge = road.Edge;
            if (edge < Pixel) {
                return KerbLine;
            }

            edge -= Pixel;
            bool isJoint = edge < face + KerbWidth && IsJoint(point, road, near);
            if (edge < face) {
                return isJoint ? KerbLine : KerbFace;
            }

            edge -= face;
            if (edge < KerbWidth) {
                // Свет падает сверху
                bool isUpperEdge = road.Up < 0f ? edge < Pixel : edge > KerbWidth - Pixel;
                return isJoint ? KerbLine : isUpperEdge ? KerbLight : Kerb;
            }

            return edge < KerbWidth + Pixel ? KerbLine : default;
        }

        // Стык там, где сменился номер камня: на изломах дороги расстояние вдоль неё прыгает
        private bool IsJoint(Vector2 point, Nearest road, List<Segment> near) {
            Vector2 step = Mathf.Abs(road.Up) > 0.7f ? Vector2.right * Pixel : Vector2.up * Pixel;
            int before = GetStone(point - step, road.Road, near), after = GetStone(point + step, road.Road, near);
            return before != Mathf.FloorToInt(road.Stone) || _missingStones.Contains((road.Road, after, road.Side));
        }

        private static int GetStone(Vector2 point, int road, List<Segment> near) {
            Nearest? best = null;
            foreach (Segment segment in near) {
                if (segment.Road != road) {
                    continue;
                }

                Nearest found = Measure(segment, point);
                if (best == null || IsCloser(found, best.Value)) {
                    best = found;
                }
            }

            return Mathf.FloorToInt(best?.Stone ?? 0f);
        }

        // Укатанная земля: край рваный, у асфальта она расходится раструбом
        private static float GetShoulderWidth(Vector2 point, float toAsphalt) {
            float flare = FlareWidth * Mathf.SmoothStep(1f, 0f, toAsphalt / FlareLength);
            return RoadLine.ShoulderWidth + flare + RaggedShoulder * (GetNoise(point, 0.8f) - 0.5f) * 2f + 0.25f * (GetNoise(point, 4.7f) - 0.5f);
        }

        private static Color32 GetSidewalk(float toAsphalt, List<Nearest> roads) {
            float inside = 0f;
            Nearest closest = default;
            foreach (Nearest road in roads) {
                if (road.Line.HasSidewalks) {
                    float across = road.Edge - RoadLine.LawnWidth;
                    float found = Mathf.Min(across, RoadLine.SidewalkWidth - across);
                    if (found > inside) {
                        inside = found;
                        closest = road;
                    }
                }
            }

            if (inside <= 0f || toAsphalt < 0f) {
                return default;
            }

            inside -= GetChip(closest, inside);
            if (inside <= 0f) {
                return default;
            }

            return inside < Pixel || IsPavementCrack(closest) ? PavementLine : inside < 5f * Pixel ? Kerb : Pavement;
        }

        // Трещина поперёк тротуара, каждая третья не доходит до второго края
        private static bool IsPavementCrack(Nearest road) {
            const int salt = 30;
            int middle = Mathf.FloorToInt(road.Along / PavementCrackStep), sideNumber = road.Road * 2 + (road.Side > 0f ? 1 : 0);
            for (int part = middle - 1; part <= middle + 1; part++) {
                float start = (part + GetHash(part, sideNumber, salt) * 0.7f) * PavementCrackStep;
                float length = GetHash(part, sideNumber, salt + 1) < 0.33f ? RoadLine.SidewalkWidth * 0.6f : RoadLine.SidewalkWidth;
                float slope = (GetHash(part, sideNumber, salt + 2) - 0.5f) * 0.5f;
                if (IsOnCrack(road.Along - start, road.Edge - RoadLine.LawnWidth, length, slope, part * 31 + sideNumber + 500)) {
                    return true;
                }
            }

            return false;
        }

        // Насколько в этом месте сколота кромка тротуара
        private static float GetChip(Nearest road, float inside) {
            const int salt = 40;
            if (inside > 6f * Pixel) {
                return 0f;
            }

            bool isOuter = road.Edge - RoadLine.LawnWidth > RoadLine.SidewalkWidth / 2f;
            int part = Mathf.FloorToInt(road.Along / ChipStep), edge = road.Road * 4 + (road.Side > 0f ? 2 : 0) + (isOuter ? 1 : 0);
            float length = Mathf.Lerp(6f, 12f, GetHash(part, edge, salt)) * Pixel, depth = Mathf.Lerp(3f, 5f, GetHash(part, edge, salt + 1)) * Pixel;
            float along = road.Along - (part + 0.1f + 0.7f * GetHash(part, edge, salt + 2)) * ChipStep;
            if (along < 0f || along > length) {
                return 0f;
            }

            // Скол глубже к середине
            return Mathf.Ceil(depth / Pixel * Mathf.Min(1f, 3f * Mathf.Min(along, length - along) / length)) * Pixel;
        }

        // Крупный пиксель, как на остальной земле
        private static float GetNoise(Vector2 point, float scale) {
            point = Snap(point);
            return Mathf.PerlinNoise(point.x * scale + 500f, point.y * scale + 500f);
        }

        private static Vector2 Snap(Vector2 point) {
            const float step = 2f * Pixel;
            return new Vector2(Mathf.Floor(point.x / step) + 0.5f, Mathf.Floor(point.y / step) + 0.5f) * step;
        }

        private static Sprite[] CreateSprites(Color32[][] pictures, int pixelsPerCell, Vector2 pivot) {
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
            return Enumerable.Range(0, pictures.Length).Select(i => Sprite.Create(texture, new Rect(i % SlotsInRow * slot + Padding, i / SlotsInRow * slot + Padding, size, size), pivot, pixelsPerCell, 0, SpriteMeshType.FullRect, Vector4.zero, false)).ToArray();
        }
    }
}
