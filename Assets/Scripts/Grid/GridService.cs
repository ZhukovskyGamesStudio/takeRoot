using System.Linq;
using System;
using System.Collections.Generic;
using UnityEngine;

public class GridService : IGridService {
    private readonly MapFromSceneObjects _map; // false - free, true - obstacle

    public event Action OnObstaclesChanged;
    public IEnumerable<GridObject> Obstacles => _map.Obstacles;
    public IReadOnlyCollection<GridObject> ViewBlockers => _map.ViewBlockers;
    public IReadOnlyCollection<Vector2Int> Walls => _map.Walls;

    public GridService(MapFromSceneObjects map) {
        _map = map;
    }

    public bool IsOccupiedPos(int x, int y) {
        return IsOccupied(new int3(x, y, 0));
    }

    public bool IsOccupiedPos(Vector3 pos) {
        return IsOccupied(ToCell(pos));
    }

    // Клетки за пределами карты считаются занятыми
    private bool IsOccupied(int3 pos) {
        return !_map.Map.TryGetValue(pos, out bool isObstacle) || isObstacle;
    }

    public void Occupy(GridObject gridObject) {
        if (_map.AddObstacle(gridObject)) {
            OnObstaclesChanged?.Invoke();
        }
    }

    public void Free(GridObject gridObject) {
        if (_map.RemoveObstacle(gridObject)) {
            OnObstaclesChanged?.Invoke();
        }
    }

    public void Plan(GridObject gridObject, bool blocksWay) {
        _map.AddPlan(gridObject, blocksWay);
    }

    public void Unplan(GridObject gridObject) {
        _map.RemovePlan(gridObject);
    }

    public bool IsPlannedPos(Vector3 pos) {
        return _map.IsPlanned(ToCell(pos));
    }

    public bool IsWall(Vector3 pos) {
        return _map.IsWall(ToCell(pos));
    }

    // Постройку можно придвинуть к стене: верхний ряд клеток прячется за ней, как у обычной мебели
    public bool CanBuild(GridObject gridObject) {
        List<Vector3> cells = gridObject.GetObjectPositions();
        float bottom = cells.Min(c => c.y);
        float top = cells.Max(c => c.y);
        return cells.All(c => OnMap(c) && !IsPlannedPos(c) && (!IsOccupiedPos(c) || c.y == top && top > bottom && IsWall(c)));
    }

    public bool OnMap(Vector3 pos) {
        return _map.Map.ContainsKey(ToCell(pos));
    }

    private static int3 ToCell(Vector3 pos) {
        return new int3(Mathf.RoundToInt(pos.x), Mathf.RoundToInt(pos.y), Mathf.RoundToInt(pos.z));
    }
}