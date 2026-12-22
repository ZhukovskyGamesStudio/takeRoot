using System;
using System.Collections.Generic;
using CodeBase.Services;
using UnityEngine;
using UnityEngine.Serialization;

public class GridObject : MonoBehaviour {
    private IGridService _grid;

    [HideInInspector]
    public int X, Y;

    public int Layer;

    public bool Obstacle;
    public int3 Position => new(X, Y, Layer);

    [Min(0)]
    public Vector2Int MultiplyGridOffset;

    public List<Vector3> FreeInteractPositions = new List<Vector3>();
    public int SizeX => MultiplyGridOffset.x + 1;
    public int SizeY => MultiplyGridOffset.y + 1;

    private IGridService Grid => _grid ??= ServiceLocator.Container.Single<IGridService>();

    public void Init() {
        var pos = transform.position;
        var newPos = new Vector3(Mathf.Floor(pos.x), Mathf.Floor(pos.y), pos.z);
        transform.position = newPos;
        X = (int)transform.position.x;
        Y = (int)transform.position.y;
    }

    public Vector3 GetObjectCenter() {
        Vector3 origin = transform.position - Vector3.one / 2; // нижний левый угол
        return origin + new Vector3(SizeX / 2f, SizeY / 2f, 0);
    }

    public List<Vector3> GetObjectPositions() {
        List<Vector3> positions = new List<Vector3>();
        for (int y = Y; y < Y + SizeY; y++)
        for (int x = X; x < X + SizeX; x++) {
            positions.Add(new Vector3(x, y, 0));
        }

        return positions;
    }

    public bool IsObstacle(int3 pos) {
        return Obstacle && pos.x >= X && pos.x < X + MultiplyGridOffset.x && pos.y >= Y && pos.y < Y + MultiplyGridOffset.y && pos.z == Layer;
    }

    public void UpdatePosition() {
        X = (int)transform.position.x;
        Y = (int)transform.position.y;
    }

    public List<Vector3> GetObjectCorners() {
        List<Vector3> corners = new(4);
        corners.Add(transform.position - Vector3.one / 2); // нижний левый
        corners.Add(transform.position - Vector3.one / 2 + new Vector3(SizeX, 0)); // нижний правый
        corners.Add(transform.position - Vector3.one / 2 + new Vector3(SizeX, SizeY)); // верхний правый
        corners.Add(transform.position - Vector3.one / 2 + new Vector3(0, SizeY)); // верхний левый
        return corners;
    }

    public Vector3? GetNeighborFreeTile(Func<Vector3, bool> isSuitable = null) {
        var objPositions = GetObjectPositions();
        for (int y = Y; y < Y + SizeY; y++)
        for (int x = X; x < X + SizeX; x++) {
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
        if (FreeInteractPositions.Count > 0)
            return FreeInteractPositions;
        var freeNeighbors = new List<Vector3>();
        var objPositions = GetObjectPositions();
        for (int y = Y; y < Y + SizeY; y++)
        for (int x = X; x < X + SizeX; x++) {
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

        return FreeInteractPositions = freeNeighbors;
    }

    public void OccupyTiles() {
        for (int y = Y; y < Y + SizeY; y++)
        for (int x = X; x < X + SizeX; x++) {
            Grid.OccupyTile(x, y);
        }
    }

    public void Destroy() {
        for (int y = Y; y < Y + SizeY; y++)
        for (int x = X; x < X + SizeX; x++) {
            Grid.FreeTile(x, y);
        }
    }
}