using UnityEngine;

public class GridService : IGridService {
    private readonly MapFromSceneObjects _map; // false - free, true - obstacle

    public GridService(MapFromSceneObjects map) {
        _map = map;
    }

    public bool IsOccupiedPos(int x, int y) {
        return IsOccupied(new int3(x, y, 0));
    }

    public bool IsOccupiedPos(Vector3 pos) {
        return IsOccupied(new int3((int)pos.x, (int)pos.y, (int)pos.z));
    }

    // Клетки за пределами карты считаются занятыми
    private bool IsOccupied(int3 pos) {
        return !_map.Map.TryGetValue(pos, out bool isObstacle) || isObstacle;
    }

    public void FreeTile(int x, int y) {
        _map.Map[new int3(x, y, 0)] = false;
        _map.CreateSimpleGraph();
    }

    public void FreeTile(Vector3 pos) {
        _map.Map[new int3((int)pos.x, (int)pos.y, (int)pos.z)] = false;
        _map.CreateSimpleGraph();
    }
    public void OccupyTile(int x, int y) {
        _map.Map[new int3(x, y, 0)] = true;
        _map.CreateSimpleGraph();
    }
    public void OccupyTile(Vector3 pos) {
        _map.Map[new int3((int)pos.x, (int)pos.y, (int)pos.z)] = true;
        _map.CreateSimpleGraph();
    }

    public bool OnMap(Vector3 pos) {
        return _map.Map.ContainsKey(new int3((int)pos.x, (int)pos.y, (int)pos.z));
    }
}