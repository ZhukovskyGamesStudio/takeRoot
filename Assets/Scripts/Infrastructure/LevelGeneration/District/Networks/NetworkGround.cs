using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Земля клетки глазами строителей сетей: где дома, асфальт и деревья, сколько стоит копать и где может лежать люк
    public class NetworkGround {
        // Дальше этого от дома уже всё равно
        public const float FarFromHouse = 12f;

        // Крышка люка вместе с каймой
        private const float Hatch = 1f;

        // До границы тротуара или дорожки с травой
        private const float ToSurfaceEdge = 1.2f;
        private const byte Street = 1, Drive = 2;

        // Стволы: по корням не копают, вплотную люк не ставят
        private const int Roots = 2;

        private readonly DistrictPlan _plan;
        private readonly float[] _toHouse, _soil;
        private readonly byte[] _asphalt;
        private readonly short[] _plots;
        private readonly bool[] _noHatch, _slanted;
        private readonly List<Vector2> _hatches = new();

        public RectInt Area { get; }
        public int Width => Area.width;
        public int Count { get; }

        public NetworkGround(DistrictPlan plan) {
            _plan = plan;
            Area = plan.Area;
            Count = Area.width * Area.height;
            _toHouse = new float[Count];
            _soil = new float[Count];
            _asphalt = new byte[Count];
            _plots = new short[Count];
            _noHatch = new bool[Count];
            _slanted = new bool[Count];
            AddHouses();
            AddRoads();
            AddThings();
        }

        public int GetIndex(Vector2Int cell) => cell.y * Width + cell.x;
        public Vector2Int GetCell(int index) => new(index % Width, index / Width);
        public float GetDistanceToHouse(int index) => _toHouse[index];
        public float GetDistanceToHouse(Vector2 point) => Area.Contains(Vector2Int.RoundToInt(point)) ? _toHouse[GetIndex(Vector2Int.RoundToInt(point))] : FarFromHouse;

        // Чей это участок: номер частного дома в плане плюс один
        public short GetPlot(int index) => _plots[index];
        public short GetPlot(PlacedHouse house) => (short)(house != null && house.Plan.IsPrivate ? _plan.Houses.IndexOf(house) + 1 : 0);

        // Во сколько обходится копать клетку для этой сети, без соседних труб
        public float GetCost(int index, NetworkKind kind) {
            const float nearHouse = 2.5f, street = 1.2f, drive = 0.4f;
            float setback = NetworkSizes.GetSetback(kind), distance = _toHouse[index], cost = 1f + _soil[index];
            if (distance < setback) {
                cost += nearHouse * (1f - distance / setback) + 0.5f;
            }

            // Стоки и так лежат под дорогой, остальным её только пересекать
            return kind.IsDrain() ? cost : cost + (_asphalt[index] == Street ? street : _asphalt[index] == Drive ? drive : 0f);
        }

        // У косой улицы копают и наискосок, а среди домов — вдоль стен
        public bool IsSlanted(int index) => _slanted[index];

        public bool IsHatchPlace(Vector2 point) {
            Vector2Int cell = Vector2Int.RoundToInt(point);
            return _plan.Owns(cell) && !_noHatch[GetIndex(cell)];
        }

        // Другой люк не ближе полутора метров
        public bool IsHatchFree(Vector2 point, bool isPair = false) {
            const float apart = 3f;
            return IsHatchPlace(point) && (!isPair || IsHatchPlace(point + Vector2.left) && IsHatchPlace(point + Vector2.right)) && _hatches.All(h => (h - point).sqrMagnitude >= apart * apart);
        }

        public void AddHatch(Vector2 point) => _hatches.Add(point);

        private void AddHouses() {
            System.Array.Fill(_toHouse, FarFromHouse);
            foreach (PlacedHouse house in _plan.Houses) {
                foreach (Vector2Int cell in house.Plan.Rooms.SelectMany(r => r.Cells).Concat(house.Plan.Walls).Concat(house.Plan.Passages.SelectMany(p => p.Area.GetCells()))) {
                    Vector2Int place = cell + house.Position;
                    if (Area.Contains(place)) {
                        _toHouse[GetIndex(place)] = 0f;
                        BlockHatch(new RectInt(place, Vector2Int.one), Hatch + 0.5f);
                    }
                }
            }

            // На землю, про которую ничего не известно, сети не заходят
            foreach (Vector2Int cell in Area.GetCells().Where(c => !_plan.IsKnown(c))) {
                _toHouse[GetIndex(cell)] = 0f;
            }

            SpreadDistances();
            AddBehindWalls();
            for (int i = 0; i < _plan.Houses.Count; i++) {
                PlacedHouse house = _plan.Houses[i];
                if (house.Plan.IsPrivate) {
                    foreach (Vector2Int cell in GetInside(house.Plot)) {
                        _plots[GetIndex(cell)] = (short)(i + 1);
                    }
                }
            }
        }

        // Сразу за домом линию на экране закрыла бы его стена. Вдоль неё не копают, поперёк можно
        private void AddBehindWalls() {
            const int wallHeight = 6;
            const float cost = 1.5f;
            for (int x = 0; x < Width; x++) {
                int left = 0;
                for (int y = 0; y < Area.height; y++) {
                    int index = y * Width + x;
                    left = _toHouse[index] == 0f ? wallHeight : left - 1;
                    if (left >= 0 && _toHouse[index] > 0f) {
                        _soil[index] += cost;
                    }
                }
            }
        }

        // Два прохода по карте: туда и обратно
        private void SpreadDistances() {
            const float diagonal = 1.414f;
            int width = Width, height = Area.height;
            for (int y = 0; y < height; y++) {
                for (int x = 0; x < width; x++) {
                    Relax(x, y, -1, 0, 1f);
                    Relax(x, y, 0, -1, 1f);
                    Relax(x, y, -1, -1, diagonal);
                    Relax(x, y, 1, -1, diagonal);
                }
            }

            for (int y = height - 1; y >= 0; y--) {
                for (int x = width - 1; x >= 0; x--) {
                    Relax(x, y, 1, 0, 1f);
                    Relax(x, y, 0, 1, 1f);
                    Relax(x, y, 1, 1, diagonal);
                    Relax(x, y, -1, 1, diagonal);
                }
            }

            void Relax(int x, int y, int right, int up, float step) {
                int nearX = x + right, nearY = y + up;
                if (nearX < 0 || nearY < 0 || nearX >= width || nearY >= height) {
                    return;
                }

                float distance = _toHouse[nearY * width + nearX] + step;
                if (distance < _toHouse[y * width + x]) {
                    _toHouse[y * width + x] = distance;
                }
            }
        }

        private void AddRoads() {
            const float zebraMargin = 1f, toLine = 1.3f, kerb = 0.4f, toKerb = 1.3f, toEdge = 1.4f;
            foreach (RoadLine road in _plan.Roads.Where(r => r.IsPaved && !r.IsTrack)) {
                float half = road.Width / 2f;
                bool hasKerb = !road.IsRough;
                List<float> zebras = _plan.Zebras.GetValueOrDefault(road);
                float along = 0f;
                for (int i = 1; i < road.Points.Count; i++) {
                    Vector2 from = road.Points[i - 1], way = road.Points[i] - from;
                    float length = way.magnitude;
                    foreach ((Vector2Int cell, float part, float aside) in GetNear(from, road.Points[i], half + kerb + toKerb)) {
                        int index = GetIndex(cell);
                        if (aside < half) {
                            byte kind = road.IsStreet ? Street : Drive;
                            _asphalt[index] = _asphalt[index] == Street ? Street : kind;
                        }

                        bool isAtKerb = hasKerb && Mathf.Abs(aside - half - kerb / 2f) < toKerb;
                        bool isAtLine = road.HasMarking && aside < toLine;
                        bool isAtZebra = aside < half + Hatch && IsNearZebra(zebras, along + part * length, ZebraPlanner.Width / 2f + zebraMargin);
                        bool isAtShoulder = !hasKerb && Mathf.Abs(aside - half) < toEdge;
                        _noHatch[index] |= isAtKerb || isAtLine || isAtZebra || isAtShoulder;
                    }

                    if (road.HasSidewalks) {
                        BlockEdge(from, road.Points[i], half + road.Lawn);
                        BlockEdge(from, road.Points[i], half + road.Lawn + road.Sidewalk);
                    }

                    along += length;
                    MarkSlanted(road, from, way);
                }
            }

            foreach (TrailLine trail in _plan.Trails.Where(t => t.IsPaved)) {
                for (int i = 1; i < trail.Points.Count; i++) {
                    BlockEdge(trail.Points[i - 1], trail.Points[i], trail.HalfWidth);
                }
            }
        }

        // Люк целиком на плитке или целиком на траве, но не на границе
        private void BlockEdge(Vector2 from, Vector2 to, float aside) {
            foreach ((Vector2Int cell, float _, float distance) in GetNear(from, to, aside + ToSurfaceEdge)) {
                _noHatch[GetIndex(cell)] |= Mathf.Abs(distance - aside) < ToSurfaceEdge;
            }
        }

        private void MarkSlanted(RoadLine road, Vector2 from, Vector2 way) {
            const float reach = 40f, slope = 0.12f;
            float least = Mathf.Min(Mathf.Abs(way.x), Mathf.Abs(way.y));
            if (!road.IsStreet || least < slope * way.magnitude) {
                return;
            }

            foreach ((Vector2Int cell, float _, float _) in GetNear(from, from + way, reach)) {
                _slanted[GetIndex(cell)] = true;
            }
        }

        private static bool IsNearZebra(List<float> zebras, float along, float reach) {
            if (zebras != null) {
                foreach (float place in zebras) {
                    if (Mathf.Abs(place - along) < reach) {
                        return true;
                    }
                }
            }

            return false;
        }

        private void AddThings() {
            const float root = 1.5f, trunk = 6f, thing = 4f, fence = 1f, play = 2f, lot = 0.8f, grounds = 1f, edge = 3f;
            const int edgeWidth = 2;
            foreach (RectInt area in _plan.Playgrounds.Concat(_plan.Surfaces)) {
                AddSoil(area, play);
            }

            foreach (RectInt area in _plan.Lots) {
                AddSoil(area, lot);
            }

            foreach (PlacedHouse house in _plan.Houses.Where(h => h.Plan.IsPublic)) {
                AddSoil(house.Grounds, grounds);
            }

            foreach (FencePlan item in _plan.Fences) {
                AddSoil(item.Area, fence);
                BlockHatch(item.Area, Hatch);
            }

            // Люк в калитке выглядит так, будто створка в него упёрлась
            const int aside = 1, before = 3;
            foreach (RectInt area in _plan.Gates.Select(g => g.Area).Concat(_plan.Gaps)) {
                BlockHatch(new RectInt(area.xMin - aside, area.yMin - before, area.width + 2 * aside, area.height + 2 * before), Hatch);
            }

            foreach (FurniturePlan item in _plan.Objects) {
                RectInt area = item.Footprint;
                bool isTree = item.Type is FurnitureType.RegularTree or FurnitureType.Birch or FurnitureType.YoungTree;
                if (isTree) {
                    AddSoil(new RectInt(area.xMin - Roots, area.yMin - Roots, area.width + 2 * Roots, area.height + 2 * Roots), root);
                }

                AddSoil(area, isTree ? trunk : thing);
                BlockHatch(area, Hatch);
            }

            foreach (Rect line in _plan.Markings) {
                Vector2Int min = Vector2Int.FloorToInt(line.min), max = Vector2Int.CeilToInt(line.max);
                BlockHatch(new RectInt(min, max - min + Vector2Int.one), 0f);
            }

            // Вдоль самого края карты трассу не видно
            AddSoil(new RectInt(0, 0, edgeWidth, Area.height), edge);
            AddSoil(new RectInt(Area.xMax - edgeWidth, 0, edgeWidth, Area.height), edge);
            AddSoil(new RectInt(0, 0, Area.width, edgeWidth), edge);
            AddSoil(new RectInt(0, Area.yMax - edgeWidth, Area.width, edgeWidth), edge);
            for (int i = 0; i < Count; i++) {
                Vector2Int cell = GetCell(i);
                _noHatch[i] |= cell.x < 1 || cell.y < 1 || cell.x >= Width - 1 || cell.y >= Area.height - 1;
            }
        }

        private void AddSoil(RectInt area, float cost) {
            foreach (Vector2Int cell in GetInside(area)) {
                _soil[GetIndex(cell)] += cost;
            }
        }

        private void BlockHatch(RectInt area, float reach) {
            int margin = Mathf.CeilToInt(reach);
            foreach (Vector2Int cell in GetInside(new RectInt(area.xMin - margin, area.yMin - margin, area.width + 2 * margin, area.height + 2 * margin))) {
                _noHatch[GetIndex(cell)] = true;
            }
        }

        private RectCells GetInside(RectInt area) {
            Vector2Int min = Vector2Int.Max(area.min, Area.min), max = Vector2Int.Max(min, Vector2Int.Min(area.max, Area.max));
            return new RectInt(min, max - min).GetCells();
        }

        // Клетки не дальше reach от отрезка: на какой доле его длины и как далеко в сторону
        public IEnumerable<(Vector2Int cell, float part, float aside)> GetNear(Vector2 from, Vector2 to, float reach) {
            Vector2 way = to - from;
            float square = Mathf.Max(way.sqrMagnitude, 0.0001f), length = Mathf.Sqrt(square);
            bool isFlat = Mathf.Abs(way.x) >= Mathf.Abs(way.y);
            float main = isFlat ? way.x : way.y, slope = Mathf.Abs(main) < 0.001f ? 0f : (isFlat ? way.y : way.x) / main, wide = reach * length / Mathf.Max(Mathf.Abs(main), 0.01f) + reach;
            float start = isFlat ? from.x : from.y, side = isFlat ? from.y : from.x;
            int first = Mathf.Max(0, Mathf.CeilToInt(Mathf.Min(start, start + main) - reach)), last = Mathf.Min((isFlat ? Width : Area.height) - 1, Mathf.FloorToInt(Mathf.Max(start, start + main) + reach));
            int limit = isFlat ? Area.height : Width;
            for (int i = first; i <= last; i++) {
                float middle = side + slope * (i - start);
                int low = Mathf.Max(0, Mathf.CeilToInt(middle - wide)), high = Mathf.Min(limit - 1, Mathf.FloorToInt(middle + wide));
                for (int j = low; j <= high; j++) {
                    Vector2Int cell = isFlat ? new Vector2Int(i, j) : new Vector2Int(j, i);
                    float part = Mathf.Clamp01(((cell.x - from.x) * way.x + (cell.y - from.y) * way.y) / square);
                    float right = from.x + way.x * part - cell.x, up = from.y + way.y * part - cell.y, distance = right * right + up * up;
                    if (distance <= reach * reach) {
                        yield return (cell, part, Mathf.Sqrt(distance));
                    }
                }
            }
        }
    }
}
