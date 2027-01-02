using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

namespace LevelGeneration {
    // Трава клетки города. Оттенок у каждого пикселя свой и зависит от места: у асфальта и тропинок пыльная и редкая,
    // под большими деревьями земля почти голая, на солнце трава выгоревшая. Поверх ложатся травинки, их вид выбирается по оттенку
    public class GrassPainter {
        // Пиксель вдвое крупнее, как у остальной земли
        public const int PixelsPerCell = 16;

        private const float Unreachable = 1000f;

        // За краем загруженного земля уходит в темноту ступенями
        private const float FadeStep = 3f;
        private static readonly float[] Fades = { 0.78f, 0.56f, 0.36f, 0.2f };
        private static readonly Color32 Beyond = new(16, 20, 16, 255);
        private const int AppleTree = 3, OldTree = 6, Shrub = 12;

        // Наименьшее пятно земли: полуширина каждой строки от середины
        private static readonly int[] Core = { 5, 5, 4, 2 };

        // Сколько рисунков у каждого вида травы, по порядку GrassKind
        private static readonly int[] Variants = { 8, 8, 4, 8, 6, 2 };

        // От сухой к сочной. Числа такие, что шестнадцать бит на пиксель их не меняют
        private static readonly Color32[] Tones = { new(123, 121, 74, 255), new(115, 121, 74, 255), new(107, 117, 66, 255), new(99, 109, 66, 255), new(90, 101, 58, 255), new(82, 93, 58, 255) };
        private static readonly float[] Steps = { 0.2f, 0.33f, 0.45f, 0.57f, 0.69f };
        private static readonly Color32 Soil = new(140, 130, 99, 255), SoilLight = new(148, 138, 107, 255), SoilDark = new(132, 121, 90, 255), SoilEdge = new(99, 101, 66, 255);

        private readonly DistrictPlan _plan;
        private readonly RectInt _area;
        private readonly Vector2 _shift;
        private readonly Vector2Int _origin;

        // Сколько клеток до вытоптанного, до ствола дерева, до многоэтажки, где траву косят, и до забора, где не косят никогда
        private readonly float[] _toTrodden, _toTrunk, _toLawn, _toFence, _toOwn;

        // Голая земля по пикселям и посаженные кустики по клеткам: нужны только во время подготовки
        private bool[] _bare;
        private GrassTuft[] _planted;

        public int Width => _area.width * PixelsPerCell;
        public int Height => _area.height * PixelsPerCell;
        public ushort[] Pixels { get; private set; }
        public List<GrassTuft> Tufts { get; } = new();

        public GrassPainter(DistrictPlan plan, int seed) {
            _plan = plan;
            _area = plan.Area;
            System.Random random = new(seed);
            _shift = new Vector2(random.Next(1000), random.Next(1000));
            // Узор привязан к месту города: у общей улицы двух кварталов трава одна и та же
            _origin = plan.Origin;
            _toOwn = GetDistances(_area.GetCells().Where(plan.Owns));
            _toTrodden = GetDistances(plan.RoadCells.Concat(plan.Paths).Concat(plan.ApronCells).Concat(plan.Passes).Concat(plan.Trails.SelectMany(t => t.GetCells())).Concat(plan.Surfaces.Concat(plan.Lots).SelectMany(s => s.GetCells())));
            // Круг под деревом виден под наклоном и потому вдвое ниже, чем шире. Под берёзой и яблоней он меньше
            _toTrunk = GetDistances(plan.Objects.Where(o => o.Type == FurnitureType.RegularTree && o.View is < AppleTree or >= OldTree and < Shrub).SelectMany(o => o.Footprint.GetCells()), 2f,
                plan.Objects.Where(o => o.Type == FurnitureType.Birch || o.Type == FurnitureType.RegularTree && o.View is >= AppleTree and < OldTree).SelectMany(o => o.Footprint.GetCells()), 1.8f);
            _toLawn = GetDistances(plan.Houses.Where(h => h.Plan.IsApartments).Select(h => h.Area).Concat(plan.Houses.Where(h => h.Plan.IsPublic).Select(h => h.Grounds)).SelectMany(a => a.GetCells()));
            _toFence = GetDistances(plan.Fences.SelectMany(f => GetBorder(f.Area)).Concat(plan.Houses.Where(h => h.Plan.IsSheds || h.Plan.IsUtility).SelectMany(h => GetBorder(h.Area))));
        }

        // Можно звать не из главного потока
        public void Prepare() {
            Pixels = new ushort[Width * Height];
            _bare = new bool[Width * Height];
            Parallel.For(0, Height, y => {
                for (int x = 0; x < Width; x++) {
                    Vector2 point = GetPoint(x, y);
                    _bare[y * Width + x] = !IsBeyond(point) && IsBare(point, GetDistance(_toTrodden, point));
                }
            });
            RemoveStrips();
            RemoveSpecks();
            Parallel.For(0, Height, y => {
                for (int x = 0; x < Width; x++) {
                    Pixels[y * Width + x] = Pack(GetColor(x, y));
                }
            });
            ScatterTufts();
            _bare = null;
        }

        public void Clear() {
            Pixels = null;
            Tufts.Clear();
        }

        private Color32 GetColor(int x, int y) {
            Vector2 point = GetPoint(x, y);
            if (IsBeyond(point)) {
                return Beyond;
            }

            // Граница ступени чуть рваная
            float outside = GetDistance(_toOwn, point);
            int fade = outside < 1f ? -1 : Mathf.FloorToInt((outside + GetNoise(point, 0.9f, 1.5f, 20) * 2f) / FadeStep);
            Color32 color = GetGroundColor(point, x, y);
            return fade < 0 ? color : fade >= Fades.Length ? Beyond : Color32.Lerp(Beyond, color, Fades[fade]);
        }

        private bool IsBeyond(Vector2 point) => GetDistance(_toOwn, point) > FadeStep * Fades.Length;

        private Color32 GetGroundColor(Vector2 point, int x, int y) {
            float trodden = GetDistance(_toTrodden, point);
            bool isBare = _bare[y * Width + x];
            // По краю земля и сухая трава перемешаны клочками
            if (IsNearEdge(x, y, isBare) && GetNoise(point, 2.7f, 4.4f, 15) > (isBare ? 0.56f : 0.4f)) {
                return Tones[GetNoise(point, 1.1f, 1.9f, 16) > 0.5f ? 1 : 0];
            }

            if (isBare) {
                // Трава нависает над проплешиной с дальней стороны
                if (y + 1 < Height && !_bare[(y + 1) * Width + x]) {
                    return SoilEdge;
                }

                // Редкие комья
                if (GetNoise(point, 4.3f, 6.1f, 17) > 0.84f) {
                    return SoilDark;
                }

                float tone = GetNoise(point, 0.4f, 0.75f, 3) * 0.8f + GetNoise(point, 2.3f, 3.7f, 13) * 0.2f;
                return tone > 0.63f ? SoilDark : tone < 0.36f ? SoilLight : Soil;
            }

            return Tones[GetTone(point, trodden)];
        }

        private bool IsNearEdge(int x, int y, bool isBare) {
            const int aside = 3, up = 2;
            return IsOther(x - aside, y) || IsOther(x + aside, y) || IsOther(x, y - up) || IsOther(x, y + up);

            bool IsOther(int i, int j) => i >= 0 && j >= 0 && i < Width && j < Height && _bare[j * Width + i] != isBare;
        }

        private Vector2 GetPoint(int x, int y) => new((x + 0.5f) / PixelsPerCell - 0.5f + _area.xMin, (y + 0.5f) / PixelsPerCell - 0.5f + _area.yMin);

        private int GetTone(Vector2 point, float trodden) {
            const float dustyReach = 2.2f, lawnReach = 60f;
            // Пятна шире, чем выше: землю видно под наклоном
            float wide = GetNoise(point, 0.028f, 0.045f, 0), patch = GetNoise(point, 0.1f, 0.19f, 1), clump = GetNoise(point, 0.55f, 1.05f, 2), blade = GetNoise(point, 3.1f, 2.3f, 4);
            float isMown = Mathf.Clamp01(1.4f - GetDistance(_toLawn, point) / lawnReach);
            // Стриженый газон ровнее пустыря
            float value = 0.5f + (wide - 0.5f) * 0.55f + (patch - 0.5f) * Mathf.Lerp(0.6f, 0.38f, isMown) + (clump - 0.5f) * Mathf.Lerp(0.3f, 0.2f, isMown) + (blade - 0.5f) * 0.14f;
            if (trodden < dustyReach) {
                value -= (0.05f + 0.4f * GetNoise(point, 0.17f, 0.23f, 10)) * Mathf.Clamp01(1f - trodden / dustyReach);
            }

            int tone = 0;
            while (tone < Steps.Length && value > Steps[tone]) {
                tone++;
            }

            return tone;
        }

        // Тонкая полоска земли читается щепкой: остаётся только то, куда помещается пятнышко Core
        private void RemoveStrips() {
            const int ragged = 3;
            bool[] cores = new bool[_bare.Length];
            Parallel.For(Core.Length, Height - Core.Length, y => {
                for (int x = Core[0] + ragged; x < Width - Core[0] - ragged; x++) {
                    int index = y * Width + x;
                    cores[index] = _bare[index] && IsAll(index);
                }
            });
            bool[] kept = new bool[_bare.Length];
            for (int index = 0; index < cores.Length; index++) {
                if (!cores[index]) {
                    continue;
                }

                // Соседние середины сразу целым отрезком
                int first = index;
                while (cores[index + 1]) {
                    index++;
                }

                for (int up = 1 - Core.Length; up < Core.Length; up++) {
                    // Рваный край пятна остаётся
                    int half = Core[Mathf.Abs(up)] + ragged, start = first + up * Width - half;
                    System.Array.Copy(_bare, start, kept, start, index - first + 2 * half + 1);
                }
            }

            _bare = kept;

            bool IsAll(int index) {
                for (int up = 1 - Core.Length; up < Core.Length; up++) {
                    int half = Core[Mathf.Abs(up)];
                    for (int x = -half; x <= half; x++) {
                        if (!_bare[index + up * Width + x]) {
                            return false;
                        }
                    }
                }

                return true;
            }
        }

        // Пятнышко в несколько пикселей читается щепкой, а не землёй
        private void RemoveSpecks() {
            const int minWidth = 36, minHeight = 14;
            List<(int y, int from, int to)> runs = new();
            List<int> parents = new();
            int above = 0;
            for (int y = 0; y < Height; y++) {
                int first = runs.Count;
                for (int x = 0; x < Width; x++) {
                    if (!_bare[y * Width + x]) {
                        continue;
                    }

                    int from = x;
                    while (x + 1 < Width && _bare[y * Width + x + 1]) {
                        x++;
                    }

                    int run = runs.Count;
                    runs.Add((y, from, x));
                    parents.Add(run);
                    while (above < first && runs[above].to < from) {
                        above++;
                    }

                    for (int i = above; i < first && runs[i].from <= x; i++) {
                        parents[Find(i)] = Find(run);
                    }
                }

                above = first;
            }

            Dictionary<int, RectInt> sizes = new();
            for (int i = 0; i < runs.Count; i++) {
                int root = Find(i);
                (int y, int from, int to) = runs[i];
                RectInt size = sizes.TryGetValue(root, out RectInt found) ? found : new RectInt(from, y, 0, 0);
                size.SetMinMax(new Vector2Int(Mathf.Min(size.xMin, from), Mathf.Min(size.yMin, y)), new Vector2Int(Mathf.Max(size.xMax, to + 1), Mathf.Max(size.yMax, y + 1)));
                sizes[root] = size;
            }

            for (int i = 0; i < runs.Count; i++) {
                RectInt size = sizes[Find(i)];
                if (size.width < minWidth || size.height < minHeight) {
                    System.Array.Clear(_bare, runs[i].y * Width + runs[i].from, runs[i].to - runs[i].from + 1);
                }
            }

            int Find(int run) {
                while (parents[run] != run) {
                    run = parents[run] = parents[parents[run]];
                }

                return run;
            }
        }

        // Голые пятна: под деревьями сплошной круг с рваным краем, чаще у дорожек, изредка посреди травы
        private bool IsBare(Vector2 point, float trodden) {
            const float reach = 3.5f, crown = 4.7f, ragged = 5f, lawnReach = 60f, grove = 11f, mostWorn = 0.14f;
            // Дальше круг под деревом не достаёт, а без мелкого узора пятно не набирает нужного: на обычном лугу хватает одного слоя шума из пяти
            const float farthest = 20f, fine = 0.4f, spare = 0.01f;
            float toTrunk = GetDistance(_toTrunk, point), nearby = Mathf.Clamp01(1f - trodden / reach);
            // В тени сомкнутых крон трава растёт клочками
            float shaded = Mathf.Clamp01(1.6f - 1.6f * toTrunk / grove), limit = 0.83f - 0.2f * shaded - 0.07f * nearby;
            float wide = GetNoise(point, 0.3f, 0.58f, 5);
            bool isFar = toTrunk > farthest;
            if (isFar && wide * 0.74f + fine < limit - mostWorn) {
                return false;
            }

            float value = wide * 0.74f + GetNoise(point, 1.3f, 2.1f, 6) * 0.26f + (GetNoise(point, 2.9f, 4.1f, 18) - 0.5f) * 0.12f;
            if (isFar && value + spare < limit - mostWorn) {
                return false;
            }

            // Вдали от людей под деревом растёт больше травы
            // Местами голые круги сливаются в одну землю на всю рощу, а местами у ствола растёт трава
            float trampled = (GetNoise(point, 0.055f, 0.1f, 19) - 0.52f) * 17f;
            float circle = trampled + crown * Mathf.Lerp(0.6f, 1f, Mathf.Clamp01(1.6f - GetDistance(_toLawn, point) / lawnReach));
            if (toTrunk < circle + (value - 0.5f) * ragged) {
                return true;
            }

            float worn = GetNoise(point, 0.06f, 0.09f, 7);
            return value > 0.83f - 0.2f * shaded - 0.07f * nearby - mostWorn * Mathf.Clamp01((worn - 0.5f) * 3f);
        }

        private float GetNoise(Vector2 point, float scaleX, float scaleY, int layer) {
            return Mathf.PerlinNoise((point.x + _origin.x) * scaleX + _shift.x + layer * 37.3f, (point.y + _origin.y) * scaleY + _shift.y + layer * 61.7f);
        }

        // Кустики травинок: в сочных местах чаще, на вытоптанном почти нет
        private void ScatterTufts() {
            _planted = new GrassTuft[_area.width * _area.height];
            // Что растёт в клетке, от соседей не зависит, а какой именно кустик — уже зависит. Клетки идут столбцами
            (GrassKind? kind, System.Random random)[] seeds = new (GrassKind?, System.Random)[_planted.Length];
            Parallel.For(0, _area.width, x => {
                for (int y = 0; y < _area.height; y++) {
                    seeds[x * _area.height + y] = GetSeed(_area.position + new Vector2Int(x, y));
                }
            });
            for (int i = 0; i < seeds.Length; i++) {
                Vector2Int cell = _area.position + new Vector2Int(i / _area.height, i % _area.height);
                if (seeds[i].kind is { } kind && (kind != GrassKind.Lawn || !IsLawnEmpty(cell))) {
                    AddTuft(cell, kind, seeds[i].random);
                }
            }
        }

        // null — в клетке ничего не растёт
        private (GrassKind? kind, System.Random random) GetSeed(Vector2Int cell) {
            if (_plan.IsBuilt(cell) || !_plan.Owns(cell)) {
                return default;
            }

            float trodden = GetDistance(_toTrodden, cell);
            System.Random random = new((cell.x + _origin.x) * 7919 ^ (cell.y + _origin.y) * 104729 ^ (int)_shift.x);
            if (_bare[(cell.y - _area.yMin) * PixelsPerCell * Width + PixelsPerCell / 2 * Width + (cell.x - _area.xMin) * PixelsPerCell + PixelsPerCell / 2]) {
                // На вытоптанном держатся редкие сухие кустики
                return (random.NextDouble() < 0.1f && GetDistance(_toTrunk, cell) > 1.5f ? GrassKind.Dry : null, random);
            }

            int tone = GetTone(cell, trodden);
            bool isMown = GetDistance(_toLawn, cell) < 45f;
            // Растут кучками, а между кучками пусто
            bool isWild = GetDistance(_toFence, cell) < 1.8f || !isMown && GetNoise(cell, 0.09f, 0.14f, 11) > 0.66f;
            if (isWild && random.NextDouble() < 0.4f) {
                return (GrassKind.Tall, random);
            }

            float density = Mathf.Clamp01((GetNoise(cell, 0.21f, 0.33f, 8) - 0.22f) * 2.4f) * (tone == 0 ? 0.5f : 0.92f);
            if (random.NextDouble() > density) {
                return default;
            }

            GrassKind kind = tone <= 1 ? GrassKind.Dry : GetNoise(cell, 0.13f, 0.2f, 9) > 0.66f ? GrassKind.Clover : isMown ? GrassKind.Lawn : random.NextDouble() < 0.05 ? GrassKind.Flower : GrassKind.Meadow;
            return (kind, random);
        }

        // Кустики газона растут островками, и длинной строчкой они не стоят
        private bool IsLawnEmpty(Vector2Int cell) {
            const float island = 0.5f;
            int index = (cell.y - _area.yMin) * _area.width + cell.x - _area.xMin;
            bool isRow = cell.x >= _area.xMin + 2 && _planted[index - 1] != null && _planted[index - 2] != null;
            return isRow || GetNoise(cell, 0.31f, 0.43f, 14) < island;
        }

        private void AddTuft(Vector2Int cell, GrassKind kind, System.Random random) {
            int count = Variants[(int)kind], number = random.Next(count);
            for (int i = 1; i < count && IsNear(cell, kind, number); i++) {
                number = (number + 1) % count;
            }

            GrassTuft tuft = new() { Cell = cell, Kind = kind, Number = number, IsFlipped = random.Next(2) == 0, Shift = new Vector2Int(random.Next(-16, 17), random.Next(-16, 17)) };
            Tufts.Add(tuft);
            _planted[(cell.y - _area.yMin) * _area.width + cell.x - _area.xMin] = tuft;
        }

        // Одинаковые кустики рядом сразу видны. Клетки идут снизу вверх, поэтому смотреть надо только назад
        private bool IsNear(Vector2Int cell, GrassKind kind, int number) {
            const int distance = 3;
            for (int y = Mathf.Max(_area.yMin, cell.y - distance); y <= cell.y; y++) {
                for (int x = Mathf.Max(_area.xMin, cell.x - distance); x <= Mathf.Min(_area.xMax - 1, cell.x + distance); x++) {
                    if (_planted[(y - _area.yMin) * _area.width + x - _area.xMin] is { } other && other.Kind == kind && other.Number == number) {
                        return true;
                    }
                }
            }

            return false;
        }

        private static IEnumerable<Vector2Int> GetBorder(RectInt area) => area.GetCells().Where(c => c.x == area.xMin || c.x == area.xMax - 1 || c.y == area.yMin || c.y == area.yMax - 1);

        private float GetDistance(float[] distances, Vector2 point) {
            float x = Mathf.Clamp(point.x - _area.xMin, 0f, _area.width - 1.001f), y = Mathf.Clamp(point.y - _area.yMin, 0f, _area.height - 1.001f);
            int left = (int)x, bottom = (int)y, index = bottom * _area.width + left;
            float across = x - left;
            float below = distances[index] + (distances[index + 1] - distances[index]) * across;
            index += _area.width;
            return below + (distances[index] + (distances[index + 1] - distances[index]) * across - below) * (y - bottom);
        }

        // Два прохода по клеткам: туда и обратно, шаг наискось длиннее
        private float[] GetDistances(IEnumerable<Vector2Int> sources, float upStep = 1f, IEnumerable<Vector2Int> weakSources = null, float weakStart = 0f) {
            float diagonal = Mathf.Sqrt(1f + upStep * upStep);
            int width = _area.width, height = _area.height;
            float[] distances = new float[width * height];
            System.Array.Fill(distances, Unreachable);
            foreach (Vector2Int cell in sources) {
                if (_area.Contains(cell)) {
                    distances[(cell.y - _area.yMin) * width + cell.x - _area.xMin] = 0f;
                }
            }

            foreach (Vector2Int cell in weakSources ?? Enumerable.Empty<Vector2Int>()) {
                int index = (cell.y - _area.yMin) * width + cell.x - _area.xMin;
                if (_area.Contains(cell)) {
                    distances[index] = Mathf.Min(distances[index], weakStart);
                }
            }

            for (int y = 0; y < height; y++) {
                for (int x = 0; x < width; x++) {
                    Spread(x, y, x - 1, y, 1f);
                    Spread(x, y, x, y - 1, upStep);
                    Spread(x, y, x - 1, y - 1, diagonal);
                    Spread(x, y, x + 1, y - 1, diagonal);
                }
            }

            for (int y = height - 1; y >= 0; y--) {
                for (int x = width - 1; x >= 0; x--) {
                    Spread(x, y, x + 1, y, 1f);
                    Spread(x, y, x, y + 1, upStep);
                    Spread(x, y, x + 1, y + 1, diagonal);
                    Spread(x, y, x - 1, y + 1, diagonal);
                }
            }

            return distances;

            void Spread(int x, int y, int fromX, int fromY, float step) {
                if (fromX >= 0 && fromY >= 0 && fromX < width && fromY < height) {
                    distances[y * width + x] = Mathf.Min(distances[y * width + x], distances[fromY * width + fromX] + step);
                }
            }
        }

        // Шестнадцать бит на пиксель: вся земля одной картинкой, и вдвое меньше памяти
        private static ushort Pack(Color32 color) => (ushort)(color.r >> 3 << 11 | color.g >> 2 << 5 | color.b >> 3);
    }

    public enum GrassKind {
        Lawn,
        Meadow,
        Dry,
        Clover,
        Tall,
        Flower
    }

    public class GrassTuft {
        public Vector2Int Cell;
        public GrassKind Kind;
        public int Number;
        public bool IsFlipped;

        // В пикселях
        public Vector2Int Shift;
    }
}
