using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

// Сколько света доходит до пола. Считается по клеткам карты: стены и двери свет не пускают, окна пускают.
// Точек вдвое больше, чем клеток, чтобы края теней были мягче
public class LightMap {
    public const int PointsPerCell = 2;

    private const float RayStep = 0.45f;
    private const int BounceSteps = 24;
    private const float BounceLoss = 0.97f;
    private const float LampSize = 0.35f;

    // Изменившиеся клетки не дальше этого друг от друга пересчитываются вместе
    private const int SameChangeDistance = 3;

    private static readonly Vector2Int[] Sides = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };
    private static readonly Vector2[] LampPoints = {
        Vector2.zero, Vector2.left * LampSize, Vector2.right * LampSize, Vector2.up * LampSize, Vector2.down * LampSize
    };

    private readonly LightingConfig _config;
    private readonly RectInt _cells;

    // Карта без полосы подвалов: туда дневной свет не попадает, и считать его незачем
    private readonly RectInt _sky;
    private readonly bool[] _isOpaque, _isWall, _isIndoor, _isFloor;

    // Лампы зажигаются и гаснут по одной, и пересчитывать остальные не нужно
    private readonly Dictionary<LightSource, (Vector2 origin, List<(int point, Color color)> spot)> _spots = new();

    // Чьи пятна сейчас сложены в Lamps
    private Dictionary<LightSource, List<(int point, Color color)>> _shownSpots = new();

    // Точки, где лампы складываются заново: место в новой сумме, счёт с единицы
    private readonly int[] _lampSums;

    public readonly int Width, Height;

    // Доля дневного света: на улице 1
    public readonly float[] Daylight;
    public readonly Color[] Lamps;

    // Прямой свет без отражений
    private readonly float[] _directDaylight;
    private readonly float[] _bounced, _nextBounced;
    private readonly bool[] _isBounced;

    public LightMap(LightingConfig config, RectInt cells) {
        _config = config;
        _cells = _sky = cells;
        while (_sky.height > 0 && Storeys.IsUnderground(_sky.yMin)) {
            _sky.yMin++;
        }

        Width = cells.width * PointsPerCell;
        Height = cells.height * PointsPerCell;
        _isOpaque = new bool[cells.width * cells.height];
        _isWall = new bool[_isOpaque.Length];
        _isIndoor = new bool[_isOpaque.Length];
        _isFloor = new bool[_isOpaque.Length];
        Daylight = new float[Width * Height];
        Lamps = new Color[Width * Height];
        _directDaylight = new float[Daylight.Length];
        _bounced = new float[Daylight.Length];
        _nextBounced = new float[Daylight.Length];
        _isBounced = new bool[Daylight.Length];
        _lampSums = new int[Daylight.Length];
    }

    // Вся карта сразу, на загрузке
    public void Init(OpaqueCells opaque, HashSet<Vector2Int> windows, HashSet<Vector2Int> floor) {
        foreach (Vector2Int cell in floor.Where(_cells.Contains)) {
            _isFloor[GetIndex(cell)] = true;
        }

        foreach (Vector2Int cell in _cells.allPositionsWithin) {
            TryChange(cell, opaque, windows);
        }

        if (_sky.width > 0 && _sky.height > 0) {
            for (IEnumerator work = SpreadDaylight(_sky, true); work.MoveNext();) { }
        }
    }

    // Дверь открыли или стену снесли: свет меняется только рядом, остальной район не пересчитываем.
    // lit — области, где стало иначе
    public IEnumerator UpdateCells(IEnumerable<Vector2Int> cells, OpaqueCells opaque, HashSet<Vector2Int> windows, List<RectInt> lit) {
        List<RectInt> changes = new();
        foreach (Vector2Int cell in cells.Where(_cells.Contains)) {
            if (!TryChange(cell, opaque, windows)) {
                continue;
            }

            RectInt change = new(cell, Vector2Int.one);
            int near = changes.FindIndex(c => Expand(c, SameChangeDistance, _cells).Contains(cell));
            if (near < 0) {
                changes.Add(change);
            } else {
                Vector2Int min = Vector2Int.Min(changes[near].min, change.min);
                changes[near] = new RectInt(min, Vector2Int.Max(changes[near].max, change.max) - min);
            }
        }

        foreach (RectInt change in changes) {
            foreach (LightSource source in _spots.Keys.Where(s => s == null || Expand(change, Mathf.CeilToInt(s.Radius) + 1, _cells).Contains(Vector2Int.RoundToInt(_spots[s].origin))).ToList()) {
                _spots.Remove(source);
            }

            RectInt inSky = Expand(change, 0, _sky);
            if (inSky.width > 0 && inSky.height > 0) {
                for (IEnumerator work = SpreadDaylight(inSky, false); work.MoveNext();) {
                    yield return null;
                }
            }

            lit.Add(Expand(change, GetDaylightReach(), _cells));
            yield return null;
        }
    }

    private int GetDaylightReach() => _config.OpeningRadius + 1 + BounceSteps / PointsPerCell;

    private bool TryChange(Vector2Int cell, OpaqueCells opaque, HashSet<Vector2Int> windows) {
        int index = GetIndex(cell);
        bool isWall = opaque.Contains(cell), isOpaque = isWall && !windows.Contains(cell), isIndoor = isWall || _isFloor[index];
        if (isWall == _isWall[index] && isOpaque == _isOpaque[index] && isIndoor == _isIndoor[index]) {
            return false;
        }

        _isWall[index] = isWall;
        _isOpaque[index] = isOpaque;
        _isIndoor[index] = isIndoor;
        return true;
    }

    private static RectInt Expand(RectInt area, int margin, RectInt limits) {
        Vector2Int min = Vector2Int.Max(limits.min, area.min - Vector2Int.one * margin);
        return new RectInt(min, Vector2Int.Min(limits.max, area.max + Vector2Int.one * margin) - min);
    }

    // Грунт вокруг подвала
    public bool IsSoil(Vector2Int cell) => _cells.Contains(cell) && !_sky.Contains(cell) && !_isIndoor[GetIndex(cell)];

    public float GetDaylight(Vector2Int cell) => _cells.Contains(cell) ? Daylight[GetPoint(cell)] : 0f;

    public float GetLampLight(Vector2Int cell) => _cells.Contains(cell) ? Lamps[GetPoint(cell)].maxColorComponent : 0f;

    private int GetPoint(Vector2Int cell) => (cell.y - _cells.y) * PointsPerCell * Width + (cell.x - _cells.x) * PointsPerCell;

    public bool IsWall(Vector2Int cell) => _cells.Contains(cell) && _isWall[GetIndex(cell)];

    private IEnumerator SpreadDaylight(RectInt changed, bool isAtOnce) {
        RectInt lit = Expand(changed, _config.OpeningRadius + 1, _sky);
        foreach (int point in GetPointsIn(lit)) {
            _directDaylight[point] = _isIndoor[GetCellIndex(point)] ? 0f : 1f;
        }

        List<(Vector2Int cell, Vector2Int inside)> openings = new();
        foreach (Vector2Int cell in Expand(lit, _config.OpeningRadius + 1, _sky).allPositionsWithin) {
            int index = GetIndex(cell);
            if (!_isIndoor[index] || _isOpaque[index]) {
                continue;
            }

            foreach (Vector2Int side in Sides) {
                if (_sky.Contains(cell + side) && !_isIndoor[GetIndex(cell + side)]) {
                    openings.Add((cell, -side));
                }
            }
        }

        // Лучи каждого проёма считаются отдельно, а складываются по очереди: на район с девятиэтажками проёмов тысячи
        // Рядом с одной дверью их единицы
        List<(int point, float light)>[] rays = new List<(int point, float light)>[openings.Count];
        if (isAtOnce) {
            Parallel.For(0, rays.Length, i => rays[i] = ShineThroughOpening(openings[i].cell, openings[i].inside, lit));
        }

        for (int i = 0; i < rays.Length; i++) {
            foreach ((int point, float light) in rays[i] ?? ShineThroughOpening(openings[i].cell, openings[i].inside, lit)) {
                _directDaylight[point] = Mathf.Min(1f, _directDaylight[point] + light);
            }

            yield return null;
        }

        for (IEnumerator work = BounceDaylight(Expand(lit, BounceSteps / PointsPerCell, _sky)); work.MoveNext();) {
            yield return null;
        }
    }

    private IEnumerable<int> GetPointsIn(RectInt cells) {
        for (int y = (cells.yMin - _cells.y) * PointsPerCell; y < (cells.yMax - _cells.y) * PointsPerCell; y++) {
            for (int x = (cells.xMin - _cells.x) * PointsPerCell; x < (cells.xMax - _cells.x) * PointsPerCell; x++) {
                yield return y * Width + x;
            }
        }
    }

    // Складывает пятна ламп заново только там, где зажглась, погасла или сдвинулась хоть одна. Порядок ламп важен:
    // от него зависит округление, и иначе цвет соседних точек дрожал бы. lit — где стало иначе
    public IEnumerator UpdateLamps(IReadOnlyList<(LightSource source, Vector2 origin)> sources, List<RectInt> lit, bool isAtOnce = false) {
        if (isAtOnce) {
            Lamp[] lamps = sources.Select(s => new Lamp(s.source, s.origin)).ToArray();
            List<(int point, Color color)>[] found = new List<(int point, Color color)>[lamps.Length];
            Parallel.For(0, lamps.Length, i => found[i] = GetSpot(lamps[i]));
            for (int i = 0; i < lamps.Length; i++) {
                _spots[sources[i].source] = (sources[i].origin, found[i]);
            }
        }

        List<(LightSource source, List<(int point, Color color)> spot)> spots = new();
        foreach ((LightSource source, Vector2 origin) in sources) {
            // Пока считали другие лампы, эту могли разобрать
            if (source == null) {
                continue;
            }

            if (!_spots.TryGetValue(source, out (Vector2 origin, List<(int point, Color color)> spot) known) || known.origin != origin) {
                known = _spots[source] = (origin, GetSpot(new Lamp(source, origin)));
                yield return null;
            }

            spots.Add((source, known.spot));
        }

        Dictionary<LightSource, List<(int point, Color color)>> shown = new();
        foreach ((LightSource source, List<(int point, Color color)> spot) in spots) {
            shown[source] = spot;
        }

        List<int> outdated = new();
        yield return Outdate(_shownSpots, shown);
        yield return Outdate(shown, _shownSpots);
        _shownSpots = shown;
        if (outdated.Count == 0) {
            yield break;
        }

        Color[] sums = new Color[outdated.Count];
        foreach ((LightSource _, List<(int point, Color color)> spot) in spots) {
            foreach ((int point, Color color) in spot) {
                if (_lampSums[point] > 0) {
                    sums[_lampSums[point] - 1] += color;
                }
            }

            yield return null;
        }

        // Разом: по свету ламп живут растения, и погаснуть на пару кадров он не должен
        for (int i = 0; i < sums.Length; i++) {
            Lamps[outdated[i]] = sums[i];
            _lampSums[outdated[i]] = 0;
        }

        IEnumerator Outdate(Dictionary<LightSource, List<(int point, Color color)>> old, Dictionary<LightSource, List<(int point, Color color)>> current) {
            foreach ((LightSource source, List<(int point, Color color)> spot) in old) {
                if (current.TryGetValue(source, out List<(int point, Color color)> same) && same == spot) {
                    continue;
                }

                // До пола не достаёт, но стену за собой освещает
                if (spot.Count == 0) {
                    if (source != null) {
                        lit.Add(new RectInt(Vector2Int.RoundToInt(source.Origin), Vector2Int.one));
                    }

                    continue;
                }

                // Точки пятна идут рядами снизу вверх
                int bottom = spot[0].point / Width / PointsPerCell, top = spot[^1].point / Width / PointsPerCell;
                lit.Add(new RectInt(_cells.xMin, _cells.yMin + bottom, _cells.width, top - bottom + 1));
                foreach ((int point, Color _) in spot) {
                    if (_lampSums[point] == 0) {
                        outdated.Add(point);
                        _lampSums[point] = outdated.Count;
                    }
                }

                yield return null;
            }
        }
    }

    // Всё, что нужно от светильника: к объектам сцены из других потоков обращаться нельзя
    private readonly struct Lamp {
        public readonly Vector2 Origin, OnFloor;
        public readonly float Height, Radius;
        public readonly Color Color;

        public Lamp(LightSource source, Vector2 origin) {
            Origin = origin;
            // До пола от светильника на стене дальше на его высоту
            OnFloor = source.Wall is { } wall ? wall + Vector2.down / 2f : source.Origin;
            Height = source.Height;
            Radius = source.Radius;
            Color = source.Color;
        }
    }

    private List<(int point, Color color)> GetSpot(Lamp lamp) {
        List<(int point, Color color)> spot = new();
        foreach (int point in GetPointsAround(lamp.Origin, lamp.Radius)) {
            Vector2 position = GetPosition(point);
            float falloff = GetFalloff(lamp, position);
            if (falloff <= 0f || _isOpaque[GetCellIndex(point)]) {
                continue;
            }

            int seen = 0;
            foreach (Vector2 offset in LampPoints) {
                seen += IsLit(lamp.Origin + offset, position) ? 1 : 0;
            }

            if (seen > 0) {
                spot.Add((point, lamp.Color * (falloff * seen / LampPoints.Length)));
            }
        }

        return spot;
    }

    private static float GetFalloff(in Lamp lamp, Vector2 floor) {
        return Fade((floor - lamp.OnFloor).sqrMagnitude + lamp.Height * lamp.Height, lamp.Radius);
    }

    // point — точка экрана на стене со светильником
    public Color GetLightOnWall(LightSource source, int point) {
        return source.Color * Fade((GetPosition(point) - (Vector2)source.transform.position).sqrMagnitude, source.Radius);
    }

    private static float Fade(float sqrDistance, float radius) {
        float light = Mathf.Max(0f, 1f - sqrDistance / (radius * radius));
        return light * light;
    }

    // Проём светит внутрь дома, сильнее всего прямо перед собой
    private List<(int point, float light)> ShineThroughOpening(Vector2Int opening, Vector2Int inside, RectInt lit) {
        List<(int point, float light)> rays = new();
        // Дверной проём открыт до пола, поэтому светлее окна, и сам порог освещён как улица
        bool isDoorway = !_isWall[GetIndex(opening)];
        float strength = _config.OpeningStrength * (isDoorway ? _config.DoorwayBonus : 1f);
        Vector2 along = new Vector2(inside.y, inside.x) / 4f;
        foreach (int point in GetPointsAround(opening, _config.OpeningRadius)) {
            int cell = GetCellIndex(point);
            if (!_isIndoor[cell] || _isOpaque[cell] || !lit.Contains(_cells.min + new Vector2Int(cell % _cells.width, cell / _cells.width))) {
                continue;
            }

            if (isDoorway && cell == GetIndex(opening)) {
                rays.Add((point, 1f));
                continue;
            }

            Vector2 position = GetPosition(point);
            Vector2 direction = position - opening;
            float forward = Vector2.Dot(direction, inside);
            float distance = direction.magnitude;
            if (forward <= 0f || distance >= _config.OpeningRadius) {
                continue;
            }

            int seen = (IsLit(opening + along, position) ? 1 : 0) + (IsLit(opening - along, position) ? 1 : 0);
            float half = distance / _config.OpeningHalfDistance;
            float edge = 1f - distance / _config.OpeningRadius;
            rays.Add((point, strength * seen / 2f * forward / distance / (1f + half * half) * Mathf.Min(1f, edge * 3f)));
        }

        return rays;
    }

    // Свет, отражённый от пола и стен: заполняет комнату и слабо затекает за угол
    private IEnumerator BounceDaylight(RectInt area) {
        // Соседние комнаты за краем тоже участвуют, но сами не меняются
        List<int> indoor = GetPointsIn(Expand(area, BounceSteps / PointsPerCell, _sky)).Where(p => _isIndoor[GetCellIndex(p)] && !_isOpaque[GetCellIndex(p)]).ToList();
        foreach (int point in indoor) {
            _isBounced[point] = true;
            _bounced[point] = _directDaylight[point];
        }

        float[] current = _bounced, next = _nextBounced;
        for (int step = 0; step < BounceSteps; step++) {
            Bounce(indoor, current, next);
            (current, next) = (next, current);
            yield return null;
        }

        foreach (int point in indoor) {
            _isBounced[point] = false;
        }

        foreach (int point in GetPointsIn(area)) {
            int cell = GetCellIndex(point);
            bool isBounced = _isIndoor[cell] && !_isOpaque[cell];
            Daylight[point] = isBounced ? Mathf.Min(1f, _directDaylight[point] + current[point] * _config.Bounce) : _directDaylight[point];
        }
    }

    private void Bounce(List<int> points, float[] current, float[] next) {
        foreach (int point in points) {
            float sum = current[point];
            int count = 1;
            AddNeighbour(point - 1);
            AddNeighbour(point + 1);
            AddNeighbour(point - Width);
            AddNeighbour(point + Width);
            next[point] = sum / count * BounceLoss;

            void AddNeighbour(int neighbour) {
                if (neighbour >= 0 && neighbour < _isBounced.Length && _isBounced[neighbour]) {
                    sum += current[neighbour];
                    count++;
                }
            }
        }
    }

    public bool IsLit(Vector2 from, Vector2 to) {
        int steps = Mathf.CeilToInt((to - from).magnitude / RayStep);
        for (int i = 0; i < steps; i++) {
            Vector2Int cell = Vector2Int.RoundToInt(Vector2.Lerp(from, to, (float)i / steps));
            if (!_cells.Contains(cell) || _isOpaque[GetIndex(cell)]) {
                return false;
            }
        }

        return true;
    }

    private IEnumerable<int> GetPointsAround(Vector2 center, float radius) {
        Vector2 local = (center - _cells.min + Vector2.one / 2f) * PointsPerCell;
        int size = Mathf.CeilToInt(radius * PointsPerCell);
        int xMin = Mathf.Max(0, (int)local.x - size), xMax = Mathf.Min(Width - 1, (int)local.x + size);
        int yMin = Mathf.Max(0, (int)local.y - size), yMax = Mathf.Min(Height - 1, (int)local.y + size);
        for (int y = yMin; y <= yMax; y++) {
            for (int x = xMin; x <= xMax; x++) {
                yield return y * Width + x;
            }
        }
    }

    private Vector2 GetPosition(int point) {
        return _cells.min - Vector2.one / 2f + new Vector2(point % Width + 0.5f, point / Width + 0.5f) / PointsPerCell;
    }

    private int GetCellIndex(int point) => point / Width / PointsPerCell * _cells.width + point % Width / PointsPerCell;

    private int GetIndex(Vector2Int cell) => (cell.y - _cells.y) * _cells.width + cell.x - _cells.x;
}
