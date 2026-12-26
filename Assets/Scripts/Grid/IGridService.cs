using System;
using System.Collections.Generic;
using UnityEngine;

public interface IGridService : IService {
    event Action OnObstaclesChanged;
    IEnumerable<GridObject> Obstacles { get; }

    bool IsOccupiedPos(int x, int y);
    bool IsOccupiedPos(Vector3 pos);
    void Occupy(GridObject gridObject);
    void Free(GridObject gridObject);
    bool OnMap(Vector3 pos);

    // Чертёж: клетки ещё свободны, но поселенцы обходят их, пока есть другой путь
    void Plan(GridObject gridObject, bool blocksWay);
    void Unplan(GridObject gridObject);
    bool IsPlannedPos(Vector3 pos);

    bool IsWall(Vector3 pos);
    bool CanBuild(GridObject gridObject);
}