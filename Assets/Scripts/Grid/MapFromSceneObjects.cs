using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class MapFromSceneObjects : MonoBehaviour {
    public Dictionary<int3, bool> Map = new(); // false - free, true - obstacle

    public SimpleGraph Graph;
    public MapRegions Regions { get; private set; }

    // Меняется вместе с картой: по нему сбрасываются сохранённые пути
    public int Version { get; private set; }

    // Препятствие и клетки, которые оно заняло
    private readonly Dictionary<GridObject, List<Vector2Int>> _obstacles = new();
    private readonly Dictionary<Vector2Int, List<GridObject>> _owners = new();
    private readonly HashSet<GridObject> _viewBlockers = new();
    private readonly HashSet<Vector2Int> _walls = new();
    private readonly Dictionary<int3, (GridObject plan, bool blocksWay)> _plannedCells = new();
    // Лестницы: единственный путь между этажами
    private readonly List<(int3 foot, int3 top)> _stairs = new();
    public IEnumerable<GridObject> Obstacles => _obstacles.Keys;
    public IReadOnlyCollection<GridObject> ViewBlockers => _viewBlockers;
    public IReadOnlyCollection<Vector2Int> Walls => _walls;

    // walls — стены без своих объектов
    public void CreateMap(IEnumerable<Vector2Int> walls = null) {
        GridObject[] gridObjects = FindObjectsByType<GridObject>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);

        foreach (GridObject obj in gridObjects) {
            obj.Init();
            if (obj.Obstacle) {
                Remember(obj);
            }

            for (int x = obj.X; x <= obj.X + obj.MultiplyGridOffset.x; x++) {
                for (int y = obj.Y; y <= obj.Y + obj.MultiplyGridOffset.y; y++) {
                    int3 pos = new(x, y, obj.Layer);
                    bool isObstacle = obj.Obstacle && obj.Contains(x, y);
                    if (!Map.TryAdd(pos, isObstacle)) {
                        Map[pos] |= isObstacle;
                    }
                }
            }
        }

        foreach (Vector2Int wall in walls ?? Enumerable.Empty<Vector2Int>()) {
            _walls.Add(wall);
            Map[new int3(wall.x, wall.y, 0)] = true;
        }

        foreach (Stairs stairs in FindObjectsByType<Stairs>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) {
            _stairs.Add((new int3(stairs.Foot.x, stairs.Foot.y, 0), new int3(stairs.Top.x, stairs.Top.y, 0)));
        }
    }

    private void ConnectStorey(SimpleGraph graph, (int3 foot, int3 top) stairs) {
        if (graph.NodesMap.ContainsKey(stairs.foot) && graph.NodesMap.ContainsKey(stairs.top)) {
            graph.SetEdge(stairs.foot, stairs.top, Stairs.PathCost, true);
        }
    }

    private void Remember(GridObject obj) {
        List<Vector2Int> cells = obj.GetObjectPositions().Select(p => new Vector2Int((int)p.x, (int)p.y)).ToList();
        _obstacles[obj] = cells;
        if (obj.BlocksView) {
            _viewBlockers.Add(obj);
        }

        foreach (Vector2Int cell in cells) {
            if (!_owners.TryGetValue(cell, out List<GridObject> owners)) {
                _owners[cell] = owners = new List<GridObject>();
            }

            owners.Add(obj);
        }
    }

    public bool AddObstacle(GridObject obj) {
        if (_obstacles.ContainsKey(obj)) {
            return false;
        }

        Remember(obj);
        foreach (Vector2Int cell in _obstacles[obj]) {
            SetCell(new int3(cell.x, cell.y, 0), true);
        }

        return true;
    }

    public void AddPlan(GridObject obj, bool blocksWay) {
        foreach (Vector3 cell in obj.GetObjectPositions()) {
            _plannedCells[new int3((int)cell.x, (int)cell.y, 0)] = (obj, blocksWay);
        }

        Version++;
    }

    public void RemovePlan(GridObject obj) {
        foreach (int3 cell in _plannedCells.Where(p => p.Value.plan == obj).Select(p => p.Key).ToList()) {
            _plannedCells.Remove(cell);
        }

        Version++;
    }

    public bool IsWall(int3 pos) {
        Vector2Int cell = new(pos.x, pos.y);
        bool isOwned = _owners.TryGetValue(cell, out List<GridObject> owners) && owners.Count > 0;
        return (isOwned || _walls.Contains(cell)) && (!isOwned || owners.All(o => o != null && o.IsWall));
    }

    public bool IsPlanned(int3 pos) => _plannedCells.ContainsKey(pos);

    public bool IsPlannedObstacle(int3 pos) => _plannedCells.Count > 0 && _plannedCells.TryGetValue(pos, out (GridObject plan, bool blocksWay) cell) && cell.blocksWay;

    public bool RemoveObstacle(GridObject obj) {
        if (!_obstacles.Remove(obj, out List<Vector2Int> cells)) {
            return false;
        }

        _viewBlockers.Remove(obj);
        // Спрайты мебели перекрывают стены: клетка свободна, только если на ней больше никто не стоит
        foreach (Vector2Int cell in cells) {
            _owners[cell].Remove(obj);
            SetCell(new int3(cell.x, cell.y, 0), _owners[cell].Count > 0 || _walls.Contains(cell));
        }

        return true;
    }

    private void SetCell(int3 pos, bool isObstacle) {
        if (Map.TryGetValue(pos, out bool wasObstacle) && wasObstacle == isObstacle) {
            return;
        }

        Map[pos] = isObstacle;
        Version++;
        if (Graph == null) {
            return;
        }

        if (isObstacle) {
            Regions.BeforeRemove(pos);
            Graph.RemoveNode(pos);
            return;
        }

        Graph.SetNode(pos);
        int3[] neighbours = {
            new(pos.x - 1, pos.y, pos.z), new(pos.x + 1, pos.y, pos.z),
            new(pos.x, pos.y - 1, pos.z), new(pos.x, pos.y + 1, pos.z)
        };
        foreach (int3 neighbour in neighbours) {
            if (Graph.NodesMap.ContainsKey(neighbour)) {
                Graph.SetEdge(pos, neighbour, 1, true);
            }
        }

        foreach ((int3 foot, int3 top) stairs in _stairs.Where(s => s.foot.Equals(pos) || s.top.Equals(pos))) {
            ConnectStorey(Graph, stairs);
        }

        Regions.Add(pos);
    }

    public SimpleGraph CreateSimpleGraph() {
        SimpleGraph graph = new();
        foreach (KeyValuePair<int3, bool> kvp in Map) {
            if (!kvp.Value) {
                graph.SetNode(kvp.Key);
            }

            int3 pos = kvp.Key;
            for (int j = -1; j <= 1; j += 2) {
                int3 neighbour = new(pos.x + j, pos.y, pos.z);
                if (graph.NodesMap.TryGetValue(pos, out _) && graph.NodesMap.TryGetValue(neighbour, out _)) {
                    graph.SetEdge(pos, neighbour, 1, true);
                }

                neighbour = new int3(pos.x, pos.y + j, pos.z);
                if (graph.NodesMap.TryGetValue(pos, out _) && graph.NodesMap.TryGetValue(neighbour, out _)) {
                    graph.SetEdge(pos, neighbour, 1, true);
                }
            }
        }

        foreach ((int3 foot, int3 top) stairs in _stairs) {
            ConnectStorey(graph, stairs);
        }

        Graph = graph;
        Regions = new MapRegions(graph);
        Version++;
        return graph;
    }

    private void OnDrawGizmos() {
        if (Graph == null) {
            return;
        }

        foreach (KeyValuePair<int3, SimpleNode> kvp in Graph.NodesMap) {
            int3 pos = kvp.Key;
            SimpleNode node = kvp.Value;
            Gizmos.color = Color.blue;
            Gizmos.DrawSphere(new Vector3(pos.x, pos.y), 0.6f);
            foreach (SimpleEdge edge in node.outgoingEdges) {
                Gizmos.color = Color.red;
                Gizmos.DrawLine(new Vector3(edge.from.pos.x, edge.from.pos.y),
                    new Vector3(edge.destinationNode.pos.x, edge.destinationNode.pos.y));
            }
        }
    }
}