using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

// Стена целая, пока клетки за ней не открыты, и срезанная, когда за неё уже заглянули
public class WallsView {
    // Столько клеток над собой закрывает спрайт целой стены
    public const int FULL_WALL_HEIGHT = Storeys.Height;

    // С такого расстояния целая стена закрывает дверь, и над ней торчал бы только край наличника
    public const int DoorCoveringDistance = 3;

    // Прорез у́же этого посреди комнаты выглядел бы щелью в стене
    private const int MinCutWidth = 3;

    private class Wall {
        public Tilemap Tilemap;
        public Vector3Int TilePosition;
        public WallTilePair Tiles;
        public bool IsCutted;

        // Проём, вместо которого нарисована сплошная стена
        public bool IsFilled;
    }

    // Обои и всё, что наклеено на стену
    private class Cover {
        public Tilemap Tilemap;
        public Vector3Int TilePosition;
        public TileBase Tile;
    }

    private readonly List<WallTilePair> _tilePairs;
    private readonly Dictionary<Vector2Int, Wall> _walls = new();

    // На одной стене бывает несколько слоёв: обои, грань между ними, кухонный фартук
    private readonly List<Dictionary<Vector2Int, Cover>> _covers = new();

    // Срез стены зависит только от стен того же ряда и клеток над ним, поэтому считается рядами
    private readonly Dictionary<int, List<Vector2Int>> _rows = new();

    // Передние стены подвалов: спереди их закрывает грунт, видно только срез
    private readonly HashSet<Vector2Int> _buried = new();
    private readonly Func<Vector2Int, bool> _isSoil;

    private readonly CellMask _full;
    private readonly HashSet<int> _outdatedRows = new();
    private readonly HashSet<Vector2Int> _outdatedTiles = new();
    private readonly HashSet<Vector2Int> _cutted = new();

    // Ряды, где поменялся срез, с прошлой перерисовки тумана
    public HashSet<int> ChangedRows { get; } = new();

    public WallsView(List<WallTilePair> tilePairs, RectInt map, Func<Vector2Int, bool> isSoil) {
        _tilePairs = tilePairs;
        _isSoil = isSoil;
        _full = new CellMask(map);
        FindWalls();
        FindCovers();
    }

    // Стены домов стоят всю игру, поэтому ищем их один раз
    private void FindWalls() {
        foreach (Tilemap tilemap in Object.FindObjectsByType<Tilemap>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) {
            if (!_tilePairs.Any(p => tilemap.ContainsTile(p.Full) || tilemap.ContainsTile(p.Cutted))) {
                continue;
            }

            foreach ((Vector3Int tilePosition, TileBase tile) in tilemap.GetExistingTiles()) {
                WallTilePair tiles = _tilePairs.Find(p => p.Full == tile || p.Cutted == tile);
                if (tiles == null) {
                    continue;
                }

                _walls[GetCell(tilemap, tilePosition)] = new Wall {
                    Tilemap = tilemap, TilePosition = tilePosition, Tiles = tiles, IsCutted = tile == tiles.Cutted
                };
            }
        }

        // Угол остаётся целым, как у верхних этажей: за ним боковая стена
        _buried.UnionWith(_walls.Keys.Where(c => _isSoil(c + Vector2Int.down) && _walls.ContainsKey(c + Vector2Int.left) && _walls.ContainsKey(c + Vector2Int.right)));
        foreach (IGrouping<int, Vector2Int> row in _walls.Keys.GroupBy(c => c.y)) {
            _rows[row.Key] = row.OrderBy(c => c.x).ToList();
        }

        foreach ((Vector2Int cell, Wall wall) in _walls) {
            _full.Set(cell, !wall.IsCutted);
        }

        OutdateAll();
        ChangedRows.UnionWith(_rows.Keys);
    }

    private void FindCovers() {
        foreach (WallCover cover in Object.FindObjectsByType<WallCover>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) {
            Tilemap tilemap = cover.GetComponent<Tilemap>();
            Dictionary<Vector2Int, Cover> layer = new();
            foreach ((Vector3Int tilePosition, TileBase tile) in tilemap.GetExistingTiles()) {
                layer[GetCell(tilemap, tilePosition)] = new Cover { Tilemap = tilemap, TilePosition = tilePosition, Tile = tile };
            }

            _covers.Add(layer);
        }
    }

    private static Vector2Int GetCell(Tilemap tilemap, Vector3Int tilePosition) => Vector2Int.RoundToInt(tilemap.GetCellCenterWorld(tilePosition));

    public bool IsFull(Vector2Int cell) => _full.Contains(cell);
    public bool IsCut(Vector2Int cell) => _walls.TryGetValue(cell, out Wall wall) && wall.IsCutted;

    public bool IsDoorCovered(IReadOnlyList<Vector2Int> doorCells) {
        for (int i = 1; i <= DoorCoveringDistance; i++) {
            bool isCovered = true;
            for (int cell = 0; cell < doorCells.Count && isCovered; cell++) {
                isCovered = IsFull(doorCells[cell] + Vector2Int.down * i);
            }

            if (isCovered) {
                return true;
            }
        }

        return false;
    }

    // Открыли эту клетку: срез мог поменяться у стен, которые её закрывают или стоят сбоку
    public void OutdateNear(Vector2Int openedCell) {
        for (int y = openedCell.y - FULL_WALL_HEIGHT; y <= openedCell.y; y++) {
            if (_rows.ContainsKey(y)) {
                _outdatedRows.Add(y);
            }
        }
    }

    public void OutdateAll() {
        _outdatedRows.UnionWith(_rows.Keys);
    }

    // Решает, какие стены срезаны. Рисует их потом DrawTiles. isKeptFull — какие стены целые, даже если за ними всё открыто
    public IEnumerator UpdateRows(CellMask openedCells, Func<Vector2Int, bool> isKeptFull) {
        foreach (int row in _outdatedRows.ToList()) {
            UpdateRow(_rows[row], openedCells, isKeptFull);
            _outdatedRows.Remove(row);
            yield return null;
        }

        // Проём закрывают стены перед ним, поэтому сплошным он становится, когда известны все
        foreach (int row in ChangedRows.SelectMany(r => Enumerable.Range(r, DoorCoveringDistance + 1)).Distinct().ToList()) {
            if (_rows.TryGetValue(row, out List<Vector2Int> cells)) {
                FillCoveredOpenings(cells);
                yield return null;
            }
        }
    }

    private void UpdateRow(List<Vector2Int> row, CellMask openedCells, Func<Vector2Int, bool> isKeptFull) {
        _cutted.Clear();
        foreach (Vector2Int cell in row) {
            if (!isKeptFull(cell) && IsSeenBehindOpening(cell, openedCells)) {
                _cutted.Add(cell);
            }
        }

        KeepNarrowCutsFull(_cutted);
        // Одинокий целый тайл посреди среза торчал бы столбиком
        _cutted.UnionWith(row.Where(c => !isKeptFull(c) && IsRoomWall(c) && _cutted.Contains(c + Vector2Int.left) && _cutted.Contains(c + Vector2Int.right)).ToList());
        foreach (Vector2Int cell in row) {
            Wall wall = _walls[cell];
            bool isCutted = _cutted.Contains(cell) || _buried.Contains(cell);
            if (wall.IsCutted == isCutted) {
                continue;
            }

            wall.IsCutted = isCutted;
            wall.IsFilled = false;
            _full.Set(cell, !isCutted);
            _outdatedTiles.Add(cell);
            ChangedRows.Add(cell.y);
        }
    }

    // В комнату заглянули через дверь и увидели только узкую полосу пола
    private void KeepNarrowCutsFull(HashSet<Vector2Int> cutted) {
        List<Vector2Int> narrow = new();
        foreach (Vector2Int start in cutted) {
            if (cutted.Contains(start + Vector2Int.left)) {
                continue;
            }

            int width = 1;
            while (width < MinCutWidth && cutted.Contains(start + Vector2Int.right * width)) {
                width++;
            }

            if (width >= MinCutWidth || !IsRoomWall(start + Vector2Int.left) && !IsRoomWall(start + Vector2Int.right * width)) {
                continue;
            }

            List<Vector2Int> cut = Enumerable.Range(0, width).Select(x => start + Vector2Int.right * x).ToList();
            if (cut.All(IsRoomWall) && !cut.Any(IsLintel)) {
                narrow.AddRange(cut);
            }
        }

        cutted.ExceptWith(narrow);
    }

    // Стена, за которой сразу пол, а не другая стена
    private bool IsRoomWall(Vector2Int cell) => _walls.ContainsKey(cell) && !_walls.ContainsKey(cell + Vector2Int.up);

    private bool IsLintel(Vector2Int cell) => _walls.TryGetValue(cell, out Wall wall) && wall.Tiles.Full is LintelTile;

    // Все поменявшиеся стены разом. Возвращает, поменялась ли хоть одна
    public bool DrawTiles() {
        if (_outdatedTiles.Count == 0) {
            return false;
        }

        Dictionary<Tilemap, (List<Vector3Int> positions, List<TileBase> tiles)> changes = new();
        foreach (Vector2Int cell in _outdatedTiles) {
            Wall wall = _walls[cell];
            Vector2Int like = wall.IsFilled ? GetBeside(cell) : cell;
            Change(wall.Tilemap, wall.TilePosition, wall.IsCutted ? wall.Tiles.Cutted : _walls[like].Tiles.Full);
            foreach (Dictionary<Vector2Int, Cover> layer in _covers) {
                if (layer.TryGetValue(cell, out Cover cover)) {
                    Change(cover.Tilemap, cover.TilePosition, wall.IsCutted || !layer.TryGetValue(like, out Cover sample) ? null : sample.Tile);
                }
            }
        }

        foreach ((Tilemap tilemap, (List<Vector3Int> positions, List<TileBase> tiles)) in changes) {
            tilemap.SetTiles(positions.ToArray(), tiles.ToArray());
        }

        _outdatedTiles.Clear();
        return true;

        void Change(Tilemap tilemap, Vector3Int position, TileBase tile) {
            if (!changes.TryGetValue(tilemap, out (List<Vector3Int> positions, List<TileBase> tiles) change)) {
                changes[tilemap] = change = (new List<Vector3Int>(), new List<TileBase>());
            }

            change.positions.Add(position);
            change.tiles.Add(tile);
        }
    }

    // Проём, который закрыла стена впереди, рисуется сплошным: иначе над ней торчит его верхний край
    private void FillCoveredOpenings(List<Vector2Int> row) {
        foreach (Vector2Int cell in row.Where(IsLintel)) {
            Wall wall = _walls[cell];
            bool isFilled = !wall.IsCutted && _walls.ContainsKey(GetBeside(cell)) && IsDoorCovered(GetOpening(cell).ToList());
            if (wall.IsFilled != isFilled) {
                wall.IsFilled = isFilled;
                _outdatedTiles.Add(cell);
            }
        }
    }

    // Стена слева от проёма
    private Vector2Int GetBeside(Vector2Int lintel) {
        while (IsLintel(lintel)) {
            lintel += Vector2Int.left;
        }

        return lintel;
    }

    // Стена над проёмом режется целиком: иначе она обрывалась бы посреди двери
    private bool IsSeenBehindOpening(Vector2Int cell, CellMask openedCells) {
        return IsLintel(cell) ? GetOpening(cell).Any(c => IsSeenBehind(c, openedCells)) : IsSeenBehind(cell, openedCells);
    }

    // Соседние клетки одного проёма
    private IEnumerable<Vector2Int> GetOpening(Vector2Int cell) {
        for (Vector2Int next = GetBeside(cell) + Vector2Int.right; IsLintel(next); next += Vector2Int.right) {
            yield return next;
        }
    }

    // Клетки, поверх которых нарисованы целые стены: туман на них закрывал бы саму стену. row — от нижнего края карты
    public void AddCoveredCells(CellMask seenCells, int row, CellMask covered) {
        for (int below = Mathf.Max(0, row - FULL_WALL_HEIGHT); below < row; below++) {
            covered.AddRow(row, seenCells, below, _full);
        }
    }

    private bool IsSeenBehind(Vector2Int cell, CellMask openedCells) {
        for (int i = 1; i <= FULL_WALL_HEIGHT; i++) {
            if (IsOpenedFloor(cell + Vector2Int.up * i, openedCells)) {
                return true;
            }
        }

        // Боковая стена: за ней видно, когда открыты клетки с обеих сторон
        return IsSideOpened(cell, Vector2Int.left, openedCells) && IsSideOpened(cell, Vector2Int.right, openedCells);
    }

    private bool IsSideOpened(Vector2Int cell, Vector2Int side, CellMask openedCells) {
        return IsOpenedFloor(cell + side, openedCells) || IsOpenedFloor(cell + side + Vector2Int.up, openedCells);
    }

    // Земля вокруг подвала не считается: на его дальней стене висят трубы, и резать её незачем
    private bool IsOpenedFloor(Vector2Int cell, CellMask openedCells) {
        return openedCells.Contains(cell) && !_walls.ContainsKey(cell) && !_isSoil(cell);
    }
}
