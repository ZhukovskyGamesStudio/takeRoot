using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

// Стена целая, пока клетки за ней не открыты, и срезанная, когда за неё уже заглянули
public class WallsView {
    // Столько клеток над собой закрывает спрайт целой стены
    public const int FULL_WALL_HEIGHT = 6;

    // С такого расстояния целая стена закрывает дверь, и над ней торчал бы только край наличника
    private const int DoorCoveringDistance = 3;

    // Прорез у́же этого посреди комнаты выглядел бы щелью в стене
    private const int MinCutWidth = 3;

    private class Wall {
        public Tilemap Tilemap;
        public Vector3Int TilePosition;
        public WallTilePair Tiles;
        public bool IsCutted;
    }

    // Обои и всё, что наклеено на стену
    private class Cover {
        public Tilemap Tilemap;
        public Vector3Int TilePosition;
        public TileBase Tile;
    }

    private readonly List<WallTilePair> _tilePairs;
    private readonly Dictionary<Vector2Int, Wall> _walls = new();
    private readonly Dictionary<Vector2Int, Cover> _covers = new();

    // Проёмы, вместо которых нарисована сплошная стена
    private readonly HashSet<Vector2Int> _filledOpenings = new();

    // Передние стены подвалов: спереди их закрывает грунт, видно только срез
    private readonly HashSet<Vector2Int> _buried = new();
    private readonly Func<Vector2Int, bool> _isSoil;

    public WallsView(List<WallTilePair> tilePairs, Func<Vector2Int, bool> isSoil) {
        _tilePairs = tilePairs;
        _isSoil = isSoil;
    }

    public void FindWalls() {
        foreach (Vector2Int cell in _filledOpenings) {
            Draw(cell, cell);
        }

        _filledOpenings.Clear();
        _walls.Clear();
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
        _buried.Clear();
        _buried.UnionWith(_walls.Keys.Where(c => _isSoil(c + Vector2Int.down) && _walls.ContainsKey(c + Vector2Int.left) && _walls.ContainsKey(c + Vector2Int.right)));
        FindCovers();
    }

    // У срезанной стены обоев на тайлмапе уже нет, поэтому найденное раньше не забываем
    private void FindCovers() {
        foreach (WallCover cover in Object.FindObjectsByType<WallCover>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) {
            Tilemap tilemap = cover.GetComponent<Tilemap>();
            foreach ((Vector3Int tilePosition, TileBase tile) in tilemap.GetExistingTiles()) {
                _covers[GetCell(tilemap, tilePosition)] = new Cover { Tilemap = tilemap, TilePosition = tilePosition, Tile = tile };
            }
        }
    }

    private static Vector2Int GetCell(Tilemap tilemap, Vector3Int tilePosition) => Vector2Int.RoundToInt(tilemap.GetCellCenterWorld(tilePosition));

    public bool IsFull(Vector2Int cell) => _walls.TryGetValue(cell, out Wall wall) && !wall.IsCutted;
    public bool IsCut(Vector2Int cell) => _walls.TryGetValue(cell, out Wall wall) && wall.IsCutted;

    public bool IsDoorCovered(IEnumerable<Vector2Int> doorCells) {
        return Enumerable.Range(1, DoorCoveringDistance).Any(i => doorCells.All(c => IsFull(c + Vector2Int.down * i)));
    }

    // Возвращает, поменялась ли хоть одна стена. isKeptFull — какие стены целые, даже если за ними всё открыто
    public bool UpdateTiles(HashSet<Vector2Int> openedCells, Func<Vector2Int, bool> isKeptFull) {
        bool isChanged = false;
        HashSet<Vector2Int> cutted = _walls.Where(w => !isKeptFull(w.Key) && IsSeenBehindOpening(w.Key, w.Value, openedCells)).Select(w => w.Key).ToHashSet();
        KeepNarrowCutsFull(cutted);
        // Одинокий целый тайл посреди среза торчал бы столбиком
        cutted.UnionWith(_walls.Keys.Where(c => !isKeptFull(c) && IsRoomWall(c) && cutted.Contains(c + Vector2Int.left) && cutted.Contains(c + Vector2Int.right)).ToList());
        cutted.UnionWith(_buried);
        foreach ((Vector2Int cell, Wall wall) in _walls) {
            bool isCutted = cutted.Contains(cell);
            if (wall.IsCutted == isCutted) {
                continue;
            }

            isChanged = true;
            wall.IsCutted = isCutted;
            _filledOpenings.Remove(cell);
            Draw(cell, cell);
        }

        if (isChanged) {
            FillCoveredOpenings();
        }

        return isChanged;
    }

    // В комнату заглянули через дверь и увидели только узкую полосу пола
    private void KeepNarrowCutsFull(HashSet<Vector2Int> cutted) {
        List<Vector2Int> narrow = new();
        foreach (Vector2Int start in cutted.Where(c => !cutted.Contains(c + Vector2Int.left))) {
            int width = 1;
            while (width < MinCutWidth && cutted.Contains(start + Vector2Int.right * width)) {
                width++;
            }

            List<Vector2Int> cut = Enumerable.Range(0, width).Select(x => start + Vector2Int.right * x).ToList();
            bool isInsideRoom = IsRoomWall(start + Vector2Int.left) || IsRoomWall(start + Vector2Int.right * width);
            if (width < MinCutWidth && isInsideRoom && cut.All(IsRoomWall) && !cut.Any(c => _walls[c].Tiles.Full is LintelTile)) {
                narrow.AddRange(cut);
            }
        }

        cutted.ExceptWith(narrow);
    }

    // Стена, за которой сразу пол, а не другая стена
    private bool IsRoomWall(Vector2Int cell) => _walls.ContainsKey(cell) && !_walls.ContainsKey(cell + Vector2Int.up);

    // Рисует в клетке такую же стену, как в другой
    private void Draw(Vector2Int cell, Vector2Int like) {
        Wall wall = _walls[cell];
        wall.Tilemap.SetTile(wall.TilePosition, wall.IsCutted ? wall.Tiles.Cutted : _walls[like].Tiles.Full);
        if (_covers.TryGetValue(cell, out Cover cover)) {
            cover.Tilemap.SetTile(cover.TilePosition, wall.IsCutted || !_covers.TryGetValue(like, out Cover sample) ? null : sample.Tile);
        }
    }

    // Проём, который закрыла стена впереди, рисуется сплошным: иначе над ней торчит его верхний край
    private void FillCoveredOpenings() {
        foreach ((Vector2Int cell, Wall wall) in _walls.Where(w => w.Value.Tiles.Full is LintelTile)) {
            List<Vector2Int> opening = GetOpening(cell).ToList();
            Vector2Int beside = new(opening.Min(c => c.x) - 1, cell.y);
            bool isFilled = !wall.IsCutted && _walls.ContainsKey(beside) && IsDoorCovered(opening);
            if (isFilled ? _filledOpenings.Add(cell) : _filledOpenings.Remove(cell)) {
                Draw(cell, isFilled ? beside : cell);
            }
        }
    }

    // Стена над проёмом режется целиком: иначе она обрывалась бы посреди двери
    private bool IsSeenBehindOpening(Vector2Int cell, Wall wall, HashSet<Vector2Int> openedCells) {
        return wall.Tiles.Full is LintelTile ? GetOpening(cell).Any(c => IsSeenBehind(c, openedCells)) : IsSeenBehind(cell, openedCells);
    }

    // Соседние клетки одного проёма
    private IEnumerable<Vector2Int> GetOpening(Vector2Int cell) {
        yield return cell;
        foreach (Vector2Int side in new[] { Vector2Int.left, Vector2Int.right }) {
            for (Vector2Int next = cell + side; _walls.TryGetValue(next, out Wall neighbour) && neighbour.Tiles.Full is LintelTile; next += side) {
                yield return next;
            }
        }
    }

    // Клетки, поверх которых нарисованы целые стены: туман на них закрывал бы саму стену
    public IEnumerable<Vector2Int> CellsCoveredByWalls(HashSet<Vector2Int> seenCells) {
        foreach ((Vector2Int cell, Wall wall) in _walls) {
            if (wall.IsCutted || !seenCells.Contains(cell)) {
                continue;
            }

            for (int i = 1; i <= FULL_WALL_HEIGHT; i++) {
                yield return cell + Vector2Int.up * i;
            }
        }
    }

    private bool IsSeenBehind(Vector2Int cell, HashSet<Vector2Int> openedCells) {
        for (int i = 1; i <= FULL_WALL_HEIGHT; i++) {
            if (IsOpenedFloor(cell + Vector2Int.up * i, openedCells)) {
                return true;
            }
        }

        // Боковая стена: за ней видно, когда открыты клетки с обеих сторон
        return IsSideOpened(cell, Vector2Int.left, openedCells) && IsSideOpened(cell, Vector2Int.right, openedCells);
    }

    private bool IsSideOpened(Vector2Int cell, Vector2Int side, HashSet<Vector2Int> openedCells) {
        return IsOpenedFloor(cell + side, openedCells) || IsOpenedFloor(cell + side + Vector2Int.up, openedCells);
    }

    // Земля вокруг подвала не считается: на его дальней стене висят трубы, и резать её незачем
    private bool IsOpenedFloor(Vector2Int cell, HashSet<Vector2Int> openedCells) {
        return openedCells.Contains(cell) && !_walls.ContainsKey(cell) && !_isSoil(cell);
    }
}
