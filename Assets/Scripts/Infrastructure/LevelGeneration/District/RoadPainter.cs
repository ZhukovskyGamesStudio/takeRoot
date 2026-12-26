using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace LevelGeneration {
    // Рисует изогнутые дороги по пикселям
    public class RoadPainter {
        private const int Pixels = 32, Padding = 1, Slot = Pixels + 2 * Padding, SlotsInRow = 60;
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

        // Половина ширины дорожки к дому
        private const float TrailWidth = 1.1f;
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

        // Бордюрные камни, на месте которых к асфальту подходит грунтовка
        private readonly HashSet<(int road, int stone, float side)> _missingStones = new();

        private struct Segment {
            public int Road;
            public RoadLine Line;
            public Vector2 From, Along;
            public float Length, Start;
        }

        private struct Nearest {
            public int Road;
            public RoadLine Line;

            // Расстояние от края асфальта, внутри дороги меньше нуля
            public float Edge, Along, Aside, Up;

            // С какой стороны от середины
            public float Side;
        }

        public RoadPainter(DistrictPlan plan) {
            _plan = plan;
        }

        public void Paint(Tilemap tilemap) {
            FindSegments();
            FindDashes();
            FindMissingStones();
            HashSet<Vector2Int> touched = new(_plan.RoadCells);
            foreach (Vector2Int cell in _plan.Paths) {
                touched.UnionWith(new RectInt(cell - Vector2Int.one, Vector2Int.one * 3).GetCells().Where(_plan.Area.Contains));
            }

            Vector2Int[] cells = touched.ToArray();
            Color32[][] pictures = new Color32[cells.Length][];
            Parallel.For(0, cells.Length, i => pictures[i] = PaintCell(cells[i]));

            List<int> drawn = Enumerable.Range(0, cells.Length).Where(i => pictures[i] != null).ToList();
            Sprite[] sprites = CreateSprites(drawn.Select(i => pictures[i]).ToList());
            TileBase[] tiles = new TileBase[drawn.Count];
            for (int i = 0; i < tiles.Length; i++) {
                // Имя Tile занято старым классом
                UnityEngine.Tilemaps.Tile tile = ScriptableObject.CreateInstance<UnityEngine.Tilemaps.Tile>();
                tile.sprite = sprites[i];
                tile.colliderType = UnityEngine.Tilemaps.Tile.ColliderType.None;
                tiles[i] = tile;
            }

            tilemap.SetTiles(drawn.Select(i => (Vector3Int)cells[i]).ToArray(), tiles);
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

        // Камень либо лежит целиком, либо его нет
        private void FindMissingStones() {
            for (int road = 0; road < _plan.Roads.Count; road++) {
                RoadLine line = _plan.Roads[road];
                int count = line.HasSidewalks ? Mathf.CeilToInt(CityCurve.GetLength(line.Points)) : 0;
                for (int stone = 0; stone < count; stone++) {
                    (Vector2 point, Vector2 direction) = CityCurve.GetPoint(line.Points, stone + 0.5f);
                    foreach (float side in new[] { -1f, 1f }) {
                        Vector2 place = point + Vector2.Perpendicular(direction) * side * line.Width / 2f;
                        if (_plan.Roads.Any(r => !r.HasSidewalks && CityCurve.GetNearest(r.Points, place).distance < r.Width / 2f + RoadLine.ShoulderWidth + FlareWidth)) {
                            _missingStones.Add((road, stone, side));
                        }
                    }
                }
            }
        }

        private void FindSegments() {
            for (int road = 0; road < _plan.Roads.Count; road++) {
                RoadLine line = _plan.Roads[road];
                float start = 0f;
                for (int i = 1; i < line.Points.Count; i++) {
                    Vector2 along = line.Points[i] - line.Points[i - 1];
                    float length = along.magnitude;
                    if (length > 0.01f) {
                        _segments.Add(new Segment { Road = road, Line = line, From = line.Points[i - 1], Along = along / length, Length = length, Start = start });
                    }

                    start += length;
                }
            }

            foreach (List<Vector2> trail in _plan.Trails) {
                float start = 0f;
                for (int i = 1; i < trail.Count; i++) {
                    Vector2 along = trail[i] - trail[i - 1];
                    _segments.Add(new Segment { From = trail[i - 1], Along = along.normalized, Length = along.magnitude, Start = start });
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
                if (GetDistance(segment, cell) < (isTrail ? TrailWidth : segment.Line.Reach + FlareWidth) + half + RaggedShoulder) {
                    (isTrail ? trails : near).Add(segment);
                }
            }

            Color32[] pixels = new Color32[Pixels * Pixels];
            List<Nearest> roads = new(), ground = new();
            bool isEmpty = true;
            for (int y = 0; y < Pixels; y++) {
                for (int x = 0; x < Pixels; x++) {
                    Vector2 point = cell + new Vector2((x + 0.5f) * Pixel - 0.5f, (y + 0.5f) * Pixel - 0.5f);
                    Color32 color = GetColor(point, near, roads, ground);
                    if (color.a == 0) {
                        color = GetTrail(Snap(point), trails);
                    }

                    isEmpty &= color.a == 0;
                    pixels[y * Pixels + x] = color;
                }
            }

            return isEmpty ? null : pixels;
        }

        private static float GetDistance(Segment segment, Vector2 point) {
            Vector2 offset = point - segment.From;
            float part = Mathf.Clamp(Vector2.Dot(offset, segment.Along), 0f, segment.Length);
            return (offset - segment.Along * part).magnitude;
        }

        private static void FindRoads(Vector2 point, List<Segment> near, List<Nearest> roads) {
            roads.Clear();
            foreach (Segment segment in near) {
                Vector2 offset = point - segment.From;
                float part = Mathf.Clamp(Vector2.Dot(offset, segment.Along), 0f, segment.Length);
                Vector2 aside = offset - segment.Along * part;
                float distance = aside.magnitude;
                Nearest found = new() {
                    Road = segment.Road, Line = segment.Line, Edge = distance - segment.Line.Width / 2f, Along = segment.Start + part, Aside = distance, Up = distance > 0f ? aside.y / distance : 0f,
                    Side = segment.Along.x * offset.y - segment.Along.y * offset.x > 0f ? 1f : -1f
                };
                int index = roads.Count - 1;
                while (index >= 0 && roads[index].Road != segment.Road) {
                    index--;
                }

                if (index < 0) {
                    roads.Add(found);
                } else if (found.Edge < roads[index].Edge) {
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
                bool isOpening = _missingStones.Contains((street.Road, Mathf.FloorToInt(street.Along), street.Side));
                if (street.Edge < 0f) {
                    return dirt != null && isOpening && GetDirtOnAsphalt(snapped, dirt.Value, -toAsphalt, ground) is { a: > 0 } spread ? spread : GetAsphalt(point, street);
                }

                Color32 kerb = GetKerb(point, street, near);
                if (kerb.a > 0) {
                    // Земля подходит к торцу последнего камня
                    return !isOpening ? kerb : dirt != null ? GetDirtRoad(snapped, dirt.Value, ground, true) : default;
                }
            }

            if (dirt is { } lane && lane.Edge < GetShoulderWidth(snapped, toAsphalt)) {
                return GetDirtRoad(snapped, lane, ground, toAsphalt < 1f);
            }

            return paved != null ? GetSidewalk(paved.Value.Edge, roads) : default;
        }

        private static Nearest? FindClosest(List<Nearest> roads, bool isPaved) {
            Nearest? best = null;
            foreach (Nearest road in roads) {
                if (road.Line.HasSidewalks == isPaved && (best == null || road.Edge < best.Value.Edge)) {
                    best = road;
                }
            }

            return best;
        }

        private Color32 GetAsphalt(Vector2 point, Nearest road) {
            bool isDash = road.Aside < DashWidth && Mathf.Repeat(road.Along, DashStep) < DashLength && _dashes.Contains((road.Road, Mathf.FloorToInt(road.Along / DashStep)));
            return isDash ? Marking : GetWornAsphalt(point, road);
        }

        // Край асфальта у съезда обкрошен, а колёса выносят на него землю
        private static Color32 GetDirtOnAsphalt(Vector2 point, Nearest dirt, float depth, List<Nearest> ground) {
            if (depth < Pixel * (2f + 3f * GetNoise(point, 2.3f))) {
                return GetDirtRoad(point, dirt, ground, true);
            }

            float rough = (GetNoise(point, 4.7f) - 0.5f) * 0.5f, length = 0.9f + 1.2f * GetNoise(point, 0.9f);
            bool isTrack = Mathf.Abs(dirt.Aside - RutDistance) + rough < RutWidth * (1f - 0.6f * depth / length);
            return isTrack && depth < length && GetNoise(point, 3.7f) > 0.3f + 0.25f * depth / length ? DirtOnAsphalt : default;
        }

        // Прямоугольные заплатки вдоль дороги
        private static Color32 GetWornAsphalt(Vector2 point, Nearest road) {
            int part = Mathf.FloorToInt(road.Along / PatchStep);
            float inside = road.Along - part * PatchStep, side = road.Side * road.Aside;
            float chance = GetHash(part, road.Road, 0), length = 1.5f + 3f * GetHash(part, road.Road, 1), width = 1f + 1.5f * GetHash(part, road.Road, 2);
            float left = (GetHash(part, road.Road, 3) - 0.5f) * (road.Line.Width - width - 1f), start = GetHash(part, road.Road, 4) * (PatchStep - length);
            float toEdge = Mathf.Min(Mathf.Min(inside - start, start + length - inside), width / 2f - Mathf.Abs(side - left));
            if (chance < PatchChance && toEdge > 0f) {
                return toEdge < Pixel * 1.5f ? PatchEdge : Patch;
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
                if (other.Line.HasSidewalks) {
                    continue;
                }

                isWorn |= other.Road != road.Road && other.Edge < 1f;
                if (other.Edge < 0f) {
                    fromRut = Mathf.Min(fromRut, Mathf.Abs(other.Aside + other.Side * wobble - RutDistance));
                }
            }

            float rough = (GetNoise(point, 4.7f) - 0.5f) * 0.35f;
            if (fromRut + rough < RutWidth) {
                return fromRut + rough < RutWidth - 0.3f && GetNoise(point, 2.1f) > 0.45f ? RutLight : Rut;
            }

            bool isMiddle = road.Aside < RutDistance - RutWidth;
            return isMiddle && !isWorn && GetNoise(point, 0.9f) + rough > 0.52f ? default : GetDirt(road.Along, road.Side * road.Aside);
        }

        // Протоптанная земля к крыльцу: посередине светлее, а на край наползает трава
        private static Color32 GetTrail(Vector2 point, List<Segment> trails) {
            const float grassy = 0.3f;
            float distance = float.MaxValue, along = 0f, side = 0f;
            foreach (Segment trail in trails) {
                float found = GetDistance(trail, point);
                if (found < distance) {
                    Vector2 offset = point - trail.From;
                    distance = found;
                    along = trail.Start + Vector2.Dot(offset, trail.Along);
                    side = trail.Along.x * offset.y - trail.Along.y * offset.x;
                }
            }

            float rough = 0.25f * (GetNoise(point, 4.7f) - 0.5f);
            float width = TrailWidth + RaggedShoulder * (GetNoise(point, 0.7f) - 0.5f) * 1.6f + rough;
            if (distance > width || distance > width - grassy && GetNoise(point, 4.1f) > 0.6f) {
                return default;
            }

            if (distance + rough * 1.6f < TreadWidth + 0.3f * (GetNoise(point, 1.1f) - 0.5f)) {
                return GetNoise(point, 2.1f) > 0.6f ? RutLight : Rut;
            }

            return GetDirt(along, side);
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
            return before != Mathf.FloorToInt(road.Along) || _missingStones.Contains((road.Road, after, road.Side));
        }

        private static int GetStone(Vector2 point, int road, List<Segment> near) {
            float best = float.MaxValue, along = 0f;
            foreach (Segment segment in near) {
                float distance = segment.Road == road ? GetDistance(segment, point) : float.MaxValue;
                if (distance < best) {
                    best = distance;
                    along = segment.Start + Mathf.Clamp(Vector2.Dot(point - segment.From, segment.Along), 0f, segment.Length);
                }
            }

            return Mathf.FloorToInt(along);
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

        private static Sprite[] CreateSprites(List<Color32[]> pictures) {
            int rows = Mathf.Max(1, Mathf.CeilToInt(pictures.Count / (float)SlotsInRow)), width = SlotsInRow * Slot;
            Color32[] atlas = new Color32[width * rows * Slot];
            Parallel.For(0, pictures.Count, i => {
                int left = i % SlotsInRow * Slot, bottom = i / SlotsInRow * Slot;
                // Крайние пиксели повторяются вокруг, иначе в щели между тайлами видно соседа по листу
                for (int y = 0; y < Slot; y++) {
                    for (int x = 0; x < Slot; x++) {
                        int fromX = Mathf.Clamp(x - Padding, 0, Pixels - 1), fromY = Mathf.Clamp(y - Padding, 0, Pixels - 1);
                        atlas[(bottom + y) * width + left + x] = pictures[i][fromY * Pixels + fromX];
                    }
                }
            });
            Texture2D texture = new(width, rows * Slot, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            texture.SetPixels32(atlas);
            texture.Apply(false, true);
            return Enumerable.Range(0, pictures.Count).Select(i => Sprite.Create(texture, new Rect(i % SlotsInRow * Slot + Padding, i / SlotsInRow * Slot + Padding, Pixels, Pixels), Vector2.one / 2f, Pixels, 0, SpriteMeshType.FullRect)).ToArray();
        }
    }
}
