using System;
using System.Collections.Generic;
using System.Linq;
using CodeBase.Services;
using UnityEngine;
using UnityEngine.Serialization;

public class GridObject : MonoBehaviour {
    private const float POSITION_ERROR = 0.001f;

    private IGridService _grid;
    private bool _isMeasured;

    [HideInInspector]
    public int X, Y;

    public int Layer;

    public bool Obstacle;

    [Tooltip("Стена или дверь: за неё не видно")]
    public bool BlocksView;

    public int3 Position => new(X, Y, Layer);

    [Min(0)]
    public Vector2Int MultiplyGridOffset;

    public int SizeX => MultiplyGridOffset.x + 1;
    public int SizeY => MultiplyGridOffset.y + 1;

    // Спрайт двери выше стены, но проход закрывает только нижний ряд клеток
    private int OccupiedSizeY => _footprint?.height ?? (BlocksView ? 1 : Mathf.Min(SizeY, _drawnSize.y));
    private int OccupiedSizeX => _footprint?.width ?? (BlocksView ? SizeX : Mathf.Min(SizeX, _drawnSize.x));
    // Дверь в боковой стене: видна ребром, а проём тянется вглубь экрана
    public bool IsEdgeOn => BlocksView && OccupiedSizeY > 1;

    public IEnumerable<Vector2Int> OccupiedCells => GetObjectPositions().Select(c => Vector2Int.RoundToInt(c));

    private int OccupiedX => X + (_footprint?.x ?? 0);
    private int OccupiedY => Y + (_footprint?.y ?? 0);

    // Точное место на полу относительно позиции: высокий шкаф у стены занимает один ряд клеток, а не всю высоту рисунка
    private RectInt? _footprint;

    // Клетка, в которую спрайт заходит меньше чем наполовину, на вид пустая — значит, она и свободна
    private Vector2Int _drawnSize = new(int.MaxValue, int.MaxValue);

    public bool IsWall => BlocksView && !TryGetComponent(out ICommandable _);

    private IGridService Grid => _grid ??= ServiceLocator.Container.Single<IGridService>();

    // Не только постройки: Unity пересоздаёт объекты тайлов стен уже после построения карты
    private void Start() {
        OccupyTiles();
    }

    public void Init() {
        var pos = transform.position;
        var newPos = new Vector3(Mathf.Floor(pos.x + POSITION_ERROR), Mathf.Floor(pos.y + POSITION_ERROR), pos.z);
        transform.position = newPos;
        MeasureDrawnSize();
        UpdatePosition();
    }

    public void SetFootprint(RectInt footprint) {
        _footprint = footprint;
    }

    private void MeasureDrawnSize() {
        Transform view = transform.Find("View");
        if (_isMeasured || BlocksView || SizeX * SizeY == 1 || view == null) {
            return;
        }

        _isMeasured = true;
        if (SpriteOpaqueBounds.TryGetWorldBounds(view.GetComponentsInChildren<SpriteRenderer>(), out Rect drawn)) {
            Vector2 origin = (Vector2)transform.position - Vector2.one / 2f;
            _drawnSize = new Vector2Int(Mathf.Max(1, Mathf.RoundToInt(drawn.xMax - origin.x)), Mathf.Max(1, Mathf.RoundToInt(drawn.yMax - origin.y)));
        }
    }

    public Vector3 GetObjectCenter() {
        Vector3 origin = transform.position - Vector3.one / 2; // нижний левый угол
        return origin + new Vector3(SizeX / 2f, SizeY / 2f, 0);
    }

    public List<Vector3> GetObjectPositions() {
        List<Vector3> positions = new List<Vector3>();
        for (int y = OccupiedY; y < OccupiedY + OccupiedSizeY; y++)
        for (int x = OccupiedX; x < OccupiedX + OccupiedSizeX; x++) {
            positions.Add(new Vector3(x, y, 0));
        }

        return positions;
    }

    public bool IsObstacle(int3 pos) {
        return Obstacle && pos.x >= X && pos.x < X + MultiplyGridOffset.x && pos.y >= Y && pos.y < Y + MultiplyGridOffset.y && pos.z == Layer;
    }

    public bool Contains(int x, int y) {
        return x >= OccupiedX && x < OccupiedX + OccupiedSizeX && y >= OccupiedY && y < OccupiedY + OccupiedSizeY;
    }

    public bool Overlaps(GridObject other) {
        return OccupiedX < other.OccupiedX + other.OccupiedSizeX && other.OccupiedX < OccupiedX + OccupiedSizeX &&
               OccupiedY < other.OccupiedY + other.OccupiedSizeY && other.OccupiedY < OccupiedY + OccupiedSizeY;
    }

    public void UpdatePosition() {
        X = Mathf.RoundToInt(transform.position.x);
        Y = Mathf.RoundToInt(transform.position.y);
    }

    public List<Vector3> GetObjectCorners() {
        List<Vector3> corners = new(4);
        corners.Add(transform.position - Vector3.one / 2); // нижний левый
        corners.Add(transform.position - Vector3.one / 2 + new Vector3(SizeX, 0)); // нижний правый
        corners.Add(transform.position - Vector3.one / 2 + new Vector3(SizeX, SizeY)); // верхний правый
        corners.Add(transform.position - Vector3.one / 2 + new Vector3(0, SizeY)); // верхний левый
        return corners;
    }

    // Встать на чужой чертёж можно, но только если больше негде
    public Vector3? GetNeighborFreeTile(Func<Vector3, bool> isSuitable = null) {
        return FindNeighborFreeTile(pos => !Grid.IsPlannedPos(pos) && (isSuitable == null || isSuitable(pos))) ??
               FindNeighborFreeTile(isSuitable);
    }

    private Vector3? FindNeighborFreeTile(Func<Vector3, bool> isSuitable) {
        var objPositions = GetObjectPositions();
        for (int y = OccupiedY; y < OccupiedY + OccupiedSizeY; y++)
        for (int x = OccupiedX; x < OccupiedX + OccupiedSizeX; x++) {
            var neighbors = new[] {
                new Vector3(x - 1, y, 0), // left
                new Vector3(x + 1, y, 0), // right
                new Vector3(x, y - 1, 0), // bot
                new Vector3(x, y + 1, 0) // top
            };
            foreach (var pos in neighbors) {
                if (objPositions.Contains(pos) || !Grid.OnMap(pos) || Grid.IsOccupiedPos(pos)) {
                    continue;
                }

                if (isSuitable == null || isSuitable(pos)) {
                    return pos;
                }
            }
        }

        return null;
    }

    public List<Vector3> GetFreeNeighbors() {
        var freeNeighbors = new List<Vector3>();
        var objPositions = GetObjectPositions();
        for (int y = OccupiedY; y < OccupiedY + OccupiedSizeY; y++)
        for (int x = OccupiedX; x < OccupiedX + OccupiedSizeX; x++) {
            var neighbors = new[] {
                new Vector3(x - 1, y, 0), // left
                new Vector3(x + 1, y, 0), // right
                new Vector3(x, y - 1, 0), // bot
                new Vector3(x, y + 1, 0) // top
            };
            foreach (var pos in neighbors) {
                if (!objPositions.Contains(pos) && !Grid.IsOccupiedPos(pos))
                    freeNeighbors.Add(pos);
            }
        }

        return freeNeighbors.OrderBy(pos => Grid.IsPlannedPos(pos)).ToList();
    }

    public void OccupyTiles() {
        if (Obstacle) {
            UpdatePosition();
            MeasureDrawnSize();
            Grid?.Occupy(this);
        }
    }

    public void FreeTiles() {
        Grid?.Free(this);
    }

    private void OnDestroy() {
        // При выгрузке сцены карта уничтожается вместе с объектами
        if (Obstacle && gameObject.scene.isLoaded) {
            FreeTiles();
        }
    }
}