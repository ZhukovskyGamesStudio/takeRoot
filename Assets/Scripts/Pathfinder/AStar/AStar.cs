using System.Collections.Generic;
using System.Linq;
using JetBrains.Annotations;
using Unity.Mathematics;
using UnityEngine;

public class AStar : IPathfindService {
    private readonly MapFromSceneObjects _graph;

    // Поселенец спрашивает один и тот же путь на каждом шаге
    private readonly Dictionary<IPathfinderUser, List<Vector2>> _lastPaths = new();

    // Дороже любого обхода: сквозь чертёж идут, только если другого пути нет
    private const float PlannedObstacleCost = 10000f;
    private int _cachedVersion, _cachedHazards;

    public AStar(MapFromSceneObjects graph) {
        _graph = graph;
    }

    public List<Vector2> FindPath(Vector2 start, Vector2 end, IPathfinderUser user) {
        ForgetPathsOfChangedMap();
        start = ToCell(start);
        end = ToCell(end);
        if (!IsReachable(start, end)) {
            return null;
        }

        if (_lastPaths.TryGetValue(user, out List<Vector2> last) && last[^1] == end && last.Contains(start)) {
            return last;
        }

        List<int3> path = FindPathInternal(_graph.Graph, ToCell3(start), ToCell3(end));
        if (path == null) {
            return null;
        }

        return _lastPaths[user] = path.Select(p => new Vector2(p.x, p.y)).ToList();
    }

    public bool IsReachable(Vector2 start, Vector2 end) {
        int3 from = ToCell3(start), to = ToCell3(end);
        if (_graph.Graph.NodesMap.ContainsKey(from)) {
            return _graph.Regions.AreConnected(from, to);
        }

        // Постройку поставили на самого поселенца: он выйдет на соседнюю клетку
        return _graph.Regions.AreConnected(new int3(from.x - 1, from.y, 0), to) || _graph.Regions.AreConnected(new int3(from.x + 1, from.y, 0), to) ||
               _graph.Regions.AreConnected(new int3(from.x, from.y - 1, 0), to) || _graph.Regions.AreConnected(new int3(from.x, from.y + 1, 0), to);
    }

    public int GetRegion(Vector2 cell) => _graph.Regions.GetRegion(ToCell3(cell));

    private static int3 ToCell3(Vector2 pos) => new(Mathf.RoundToInt(pos.x), Mathf.RoundToInt(pos.y), 0);

    // Построили или снесли препятствие: старые пути могут вести сквозь него
    private void ForgetPathsOfChangedMap() {
        if (_cachedVersion == _graph.Version && _cachedHazards == Survival.PathHazards.Version) {
            return;
        }

        _cachedVersion = _graph.Version;
        _cachedHazards = Survival.PathHazards.Version;
        _lastPaths.Clear();
    }

    private static Vector2 ToCell(Vector2 pos) {
        return new Vector2(Mathf.RoundToInt(pos.x), Mathf.RoundToInt(pos.y));
    }

    private List<int3> FindPathInternal(SimpleGraph graph, int3 startPos, int3 endPos) {
        if (!graph.NodesMap.TryGetValue(endPos, out SimpleNode endNode)) {
            return null;
        }

        if (!graph.NodesMap.TryGetValue(startPos, out SimpleNode startNode)) {
            return FindPathOutOfObstacle(graph, startPos, endPos);
        }

        SortedSet<(float f, int insertOrder, SimpleNode node)> openSet = new(new NodeComparer());
        Dictionary<SimpleNode, SimpleNode> cameFrom = new();
        Dictionary<SimpleNode, float> gScore = new();
        Dictionary<SimpleNode, float> fScore = new();
        int insertCounter = 0;

        gScore[startNode] = 0;
        fScore[startNode] = Heuristic(startPos, endPos);
        openSet.Add((fScore[startNode], insertCounter++, startNode));

        while (openSet.Count > 0) {
            SimpleNode current = openSet.Min.node;
            openSet.Remove(openSet.Min);

            if (current == endNode) {
                List<int3> result = new();
                while (cameFrom.ContainsKey(current)) {
                    result.Add(current.pos);
                    current = cameFrom[current];
                }

                result.Add(startPos);
                result.Reverse();
                return result;
            }

            foreach (SimpleEdge edge in current.outgoingEdges) {
                SimpleNode neighbor = edge.destinationNode;
                float tentativeG = gScore[current] + edge.weight + (_graph.IsPlannedObstacle(neighbor.pos) ? PlannedObstacleCost : 0f) + Survival.PathHazards.GetCost(neighbor.pos.x, neighbor.pos.y);

                if (!gScore.ContainsKey(neighbor) || tentativeG < gScore[neighbor]) {
                    cameFrom[neighbor] = current;
                    gScore[neighbor] = tentativeG;
                    fScore[neighbor] = tentativeG + Heuristic(neighbor.pos, endPos);
                    openSet.Add((fScore[neighbor], insertCounter++, neighbor));
                }
            }
        }

        return null;
    }

    // Постройку поставили прямо на поселенца: выпускаем его на соседнюю свободную клетку
    private List<int3> FindPathOutOfObstacle(SimpleGraph graph, int3 startPos, int3 endPos) {
        int3[] neighbours = {
            new(startPos.x - 1, startPos.y, startPos.z),
            new(startPos.x + 1, startPos.y, startPos.z),
            new(startPos.x, startPos.y - 1, startPos.z),
            new(startPos.x, startPos.y + 1, startPos.z)
        };

        List<int3> best = null;
        foreach (int3 neighbour in neighbours) {
            if (!graph.NodesMap.ContainsKey(neighbour)) {
                continue;
            }

            List<int3> path = FindPathInternal(graph, neighbour, endPos);
            if (path != null && (best == null || path.Count < best.Count)) {
                best = path;
            }
        }

        best?.Insert(0, startPos);
        return best;
    }

    private float Heuristic(int3 a, int3 b) {
        // Этажи на карте далеко друг от друга, а в доме — один над другим
        return math.abs(a.x - b.x) + math.abs(Storeys.GetGroundY(a.y) - Storeys.GetGroundY(b.y));
    }

    private class NodeComparer : IComparer<(float f, int insertOrder, SimpleNode node)> {
        public int Compare((float f, int insertOrder, SimpleNode node) x, (float f, int insertOrder, SimpleNode node) y) {
            int cmp = x.f.CompareTo(y.f);
            if (cmp != 0) {
                return cmp;
            }

            cmp = x.insertOrder.CompareTo(y.insertOrder);
            if (cmp != 0) {
                return cmp;
            }

            return x.node.GetHashCode().CompareTo(y.node.GetHashCode()); // или ReferenceEquals
        }
    }
}
