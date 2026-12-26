using System.Collections.Generic;
using UnityEngine;

// Сколько света доходит до пола. Считается по клеткам карты: стены и двери свет не пускают, окна пускают.
// Точек вдвое больше, чем клеток, чтобы края теней были мягче
public class LightMap {
    public const int PointsPerCell = 2;

    private const float RayStep = 0.45f;
    private const int BounceSteps = 24;
    private const float BounceLoss = 0.97f;
    private const float LampSize = 0.35f;

    private static readonly Vector2Int[] Sides = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };
    private static readonly Vector2[] LampPoints = {
        Vector2.zero, Vector2.left * LampSize, Vector2.right * LampSize, Vector2.up * LampSize, Vector2.down * LampSize
    };

    private readonly LightingConfig _config;
    private readonly RectInt _cells;
    private readonly bool[] _isOpaque, _isWall, _isIndoor;

    // Лампы зажигаются и гаснут по одной, и пересчитывать остальные не нужно
    private readonly Dictionary<LightSource, (Vector2 origin, List<(int point, Color color)> spot)> _spots = new();

    public readonly int Width, Height;

    // Доля дневного света: на улице 1
    public readonly float[] Daylight;
    public readonly Color[] Lamps;

    public LightMap(LightingConfig config, RectInt cells) {
        _config = config;
        _cells = cells;
        Width = cells.width * PointsPerCell;
        Height = cells.height * PointsPerCell;
        _isOpaque = new bool[cells.width * cells.height];
        _isWall = new bool[_isOpaque.Length];
        _isIndoor = new bool[_isOpaque.Length];
        Daylight = new float[Width * Height];
        Lamps = new Color[Width * Height];
    }

    public void SetCells(HashSet<Vector2Int> walls, HashSet<Vector2Int> windows, HashSet<Vector2Int> floor) {
        _spots.Clear();
        for (int i = 0; i < _isOpaque.Length; i++) {
            Vector2Int cell = _cells.min + new Vector2Int(i % _cells.width, i / _cells.width);
            _isWall[i] = walls.Contains(cell);
            _isOpaque[i] = _isWall[i] && !windows.Contains(cell);
            _isIndoor[i] = _isWall[i] || floor.Contains(cell);
        }
    }

    public bool IsWall(Vector2Int cell) => _cells.Contains(cell) && _isWall[GetIndex(cell)];

    public void SpreadDaylight() {
        for (int i = 0; i < Daylight.Length; i++) {
            Daylight[i] = _isIndoor[GetCellIndex(i)] ? 0f : 1f;
        }

        foreach (Vector2Int cell in _cells.allPositionsWithin) {
            int index = GetIndex(cell);
            if (!_isIndoor[index] || _isOpaque[index]) {
                continue;
            }

            foreach (Vector2Int side in Sides) {
                if (_cells.Contains(cell + side) && !_isIndoor[GetIndex(cell + side)]) {
                    ShineThroughOpening(cell, -side);
                }
            }
        }

        BounceDaylight();
    }

    public void SpreadLamps(IEnumerable<LightSource> sources) {
        System.Array.Clear(Lamps, 0, Lamps.Length);
        foreach (LightSource source in sources) {
            Vector2 origin = source.Origin;
            if (!_spots.TryGetValue(source, out (Vector2 origin, List<(int point, Color color)> spot) known) || known.origin != origin) {
                known = _spots[source] = (origin, GetSpot(source, origin));
            }

            foreach ((int point, Color color) in known.spot) {
                Lamps[point] += color;
            }
        }
    }

    private List<(int point, Color color)> GetSpot(LightSource source, Vector2 origin) {
        List<(int point, Color color)> spot = new();
        foreach (int point in GetPointsAround(origin, source.Radius)) {
            Vector2 position = GetPosition(point);
            float distance = (position - origin).magnitude / source.Radius;
            if (distance >= 1f || _isOpaque[GetCellIndex(point)]) {
                continue;
            }

            int seen = 0;
            foreach (Vector2 offset in LampPoints) {
                seen += IsLit(origin + offset, position) ? 1 : 0;
            }

            if (seen > 0) {
                float falloff = 1f - distance * distance;
                spot.Add((point, source.Color * (falloff * falloff * seen / LampPoints.Length)));
            }
        }

        return spot;
    }

    // Проём светит внутрь дома, сильнее всего прямо перед собой
    private void ShineThroughOpening(Vector2Int opening, Vector2Int inside) {
        // Дверной проём открыт до пола, поэтому светлее окна, и сам порог освещён как улица
        bool isDoorway = !_isWall[GetIndex(opening)];
        float strength = _config.OpeningStrength * (isDoorway ? _config.DoorwayBonus : 1f);
        Vector2 along = new Vector2(inside.y, inside.x) / 4f;
        foreach (int point in GetPointsAround(opening, _config.OpeningRadius)) {
            int cell = GetCellIndex(point);
            if (!_isIndoor[cell] || _isOpaque[cell]) {
                continue;
            }

            if (isDoorway && cell == GetIndex(opening)) {
                Daylight[point] = 1f;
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
            Daylight[point] = Mathf.Min(1f, Daylight[point] + strength * seen / 2f * forward / distance / (1f + half * half) * Mathf.Min(1f, edge * 3f));
        }
    }

    // Свет, отражённый от пола и стен: заполняет комнату и слабо затекает за угол
    private void BounceDaylight() {
        List<int> indoor = new();
        for (int i = 0; i < Daylight.Length; i++) {
            int cell = GetCellIndex(i);
            if (_isIndoor[cell] && !_isOpaque[cell]) {
                indoor.Add(i);
            }
        }

        bool[] isInside = new bool[Daylight.Length];
        foreach (int point in indoor) {
            isInside[point] = true;
        }

        float[] current = (float[])Daylight.Clone();
        float[] next = new float[Daylight.Length];
        for (int step = 0; step < BounceSteps; step++) {
            foreach (int point in indoor) {
                float sum = current[point];
                int count = 1;
                AddNeighbour(point - 1);
                AddNeighbour(point + 1);
                AddNeighbour(point - Width);
                AddNeighbour(point + Width);
                next[point] = sum / count * BounceLoss;

                void AddNeighbour(int neighbour) {
                    if (neighbour >= 0 && neighbour < isInside.Length && isInside[neighbour]) {
                        sum += current[neighbour];
                        count++;
                    }
                }
            }

            (current, next) = (next, current);
        }

        foreach (int point in indoor) {
            Daylight[point] = Mathf.Min(1f, Daylight[point] + current[point] * _config.Bounce);
        }
    }

    private bool IsLit(Vector2 from, Vector2 to) {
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
