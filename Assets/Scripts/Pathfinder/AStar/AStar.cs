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

    // Очередь одна на все поиски, а цена дороги лежит в самих клетках: город большой, и словари на каждый поиск стоили дороже самого обхода
    private readonly NodeHeap _open = new();
    private int _search;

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

        _search++;
        _open.Clear();
        int endX = endPos.x, endY = endNode.GroundY;
        bool hasHazards = Survival.PathHazards.HasAny;
        Visit(startNode, null, 0f, math.abs(startPos.x - endX) + math.abs(startNode.GroundY - endY));
        while (_open.Count > 0) {
            SimpleNode current = _open.Pop(out float estimate);
            if (current == endNode) {
                return CollectPath(startNode, endNode);
            }

            // До этой клетки уже нашлась дорога короче, её и обошли
            if (estimate > current.Estimate) {
                continue;
            }

            List<SimpleEdge> edges = current.outgoingEdges;
            for (int i = 0; i < edges.Count; i++) {
                SimpleEdge edge = edges[i];
                SimpleNode neighbor = edge.destinationNode;
                float cost = current.Cost + edge.weight;
                bool isSeen = neighbor.Search == _search;
                if (isSeen && cost >= neighbor.Cost) {
                    continue;
                }

                // Чертежи и опасные места только дороже: у обойдённых клеток о них и не спрашиваем
                cost += (_graph.IsPlannedObstacle(neighbor.pos) ? PlannedObstacleCost : 0f) + (hasHazards ? Survival.PathHazards.GetCost(neighbor.pos.x, neighbor.pos.y) : 0f);
                if (!isSeen || cost < neighbor.Cost) {
                    Visit(neighbor, current, cost, math.abs(neighbor.pos.x - endX) + math.abs(neighbor.GroundY - endY));
                }
            }
        }

        return null;
    }

    private void Visit(SimpleNode node, SimpleNode from, float cost, float left) {
        node.Search = _search;
        node.From = from;
        node.Cost = cost;
        node.Estimate = cost + left;
        _open.Push(node, node.Estimate);
    }

    private static List<int3> CollectPath(SimpleNode start, SimpleNode end) {
        List<int3> path = new();
        for (SimpleNode node = end; node != start; node = node.From) {
            path.Add(node.pos);
        }

        path.Add(start.pos);
        path.Reverse();
        return path;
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
}
