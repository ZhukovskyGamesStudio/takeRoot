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

    public WallsView(List<WallTilePair> tilePairs) {
        _tilePairs = tilePairs;
    }

    public void FindWalls() {
        _walls.Clear();
        foreach (Tilemap tilemap in Object.FindObjectsByType<Tilemap>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) {
            if (!_tilePairs.Any(p => tilemap.ContainsTile(p.Full) || tilemap.ContainsTile(p.Cutted))) {
                continue;
            }

            foreach (Vector3Int tilePosition in tilemap.cellBounds.allPositionsWithin) {
                TileBase tile = tilemap.GetTile(tilePosition);
                WallTilePair tiles = tile == null ? null : _tilePairs.Find(p => p.Full == tile || p.Cutted == tile);
                if (tiles == null) {
                    continue;
                }

                _walls[GetCell(tilemap, tilePosition)] = new Wall {
                    Tilemap = tilemap, TilePosition = tilePosition, Tiles = tiles, IsCutted = tile == tiles.Cutted
                };
            }
        }

        FindCovers();
    }

    // У срезанной стены обоев на тайлмапе уже нет, поэтому найденное раньше не забываем
    private void FindCovers() {
        foreach (WallCover cover in Object.FindObjectsByType<WallCover>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) {
            Tilemap tilemap = cover.GetComponent<Tilemap>();
            foreach (Vector3Int tilePosition in tilemap.cellBounds.allPositionsWithin) {
                TileBase tile = tilemap.GetTile(tilePosition);
                if (tile != null) {
                    _covers[GetCell(tilemap, tilePosition)] = new Cover { Tilemap = tilemap, TilePosition = tilePosition, Tile = tile };
                }
            }
        }
    }

    private static Vector2Int GetCell(Tilemap tilemap, Vector3Int tilePosition) => Vector2Int.RoundToInt(tilemap.GetCellCenterWorld(tilePosition));

    public bool IsFull(Vector2Int cell) => _walls.TryGetValue(cell, out Wall wall) && !wall.IsCutted;

    // Возвращает, поменялась ли хоть одна стена. isKeptFull — какие стены целые, даже если за ними всё открыто
    public bool UpdateTiles(HashSet<Vector2Int> openedCells, Func<Vector2Int, bool> isKeptFull) {
        bool isChanged = false;
        foreach ((Vector2Int cell, Wall wall) in _walls) {
            bool isCutted = !isKeptFull(cell) && IsSeenBehind(cell, openedCells);
            if (wall.IsCutted == isCutted) {
                continue;
            }

            isChanged = true;
            wall.IsCutted = isCutted;
            wall.Tilemap.SetTile(wall.TilePosition, isCutted ? wall.Tiles.Cutted : wall.Tiles.Full);
            if (_covers.TryGetValue(cell, out Cover cover)) {
                cover.Tilemap.SetTile(cover.TilePosition, isCutted ? null : cover.Tile);
            }
        }

        return isChanged;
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

    private bool IsOpenedFloor(Vector2Int cell, HashSet<Vector2Int> openedCells) {
        return openedCells.Contains(cell) && !_walls.ContainsKey(cell);
    }
}
