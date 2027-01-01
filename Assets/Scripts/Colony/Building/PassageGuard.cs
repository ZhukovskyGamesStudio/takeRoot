using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Мебель вплотную к мебели замуровывает людей: пара учёных за столом умерла от жажды в двух шагах от кулера
public class PassageGuard {
    // Столько клеток уже не закуток: отсюда есть куда идти
    private const int OpenSize = 400;

    private readonly MapFromSceneObjects _map;
    private readonly HashSet<Vector2Int> _workplaces;
    private readonly IReadOnlyCollection<GridObject> _furniture;
    private readonly Queue<SimpleNode> _queue = new();
    private readonly Dictionary<int3, int> _seen = new();
    private Vector2Int? _checked;
    private int _version;
    private bool _isFree;

    // furniture — то, к чему подходят с любой стороны: печку, ящик, бак
    public PassageGuard(HashSet<Vector2Int> workplaces, IReadOnlyCollection<GridObject> furniture) {
        _furniture = furniture;
        _map = UnityEngine.Object.FindAnyObjectByType<MapFromSceneObjects>();
        _workplaces = workplaces;
    }

    // Останется ли проход ко всем, кто стоит или работает рядом
    public bool Allows(GridObject blueprint) {
        Vector2Int position = Vector2Int.RoundToInt(blueprint.transform.position);
        if (_checked != position || _version != _map.Version) {
            _checked = position;
            _version = _map.Version;
            _isFree = !Walls(blueprint);
        }

        return _isFree;
    }

    private bool Walls(GridObject blueprint) {
        HashSet<int3> body = blueprint.GetObjectPositions().Select(p => new int3(Mathf.RoundToInt(p.x), Mathf.RoundToInt(p.y), 0)).ToHashSet();
        HashSet<int3> people = _workplaces.Concat(ActiveObjects<AI.Settler>.All.Where(s => !s.Data.Dead).Select(s => s.PosOnGrid)).Select(c => new int3(c.x, c.y, 0)).ToHashSet();
        // Прижатая ящиками печка гасла на третий день зимы: угля полно, а подойти к ней не с чего
        List<(int size, bool hasPeople)> parts = new();
        _seen.Clear();
        foreach (int3 cell in body) {
            if (!_map.Graph.TryGetNode(cell, out SimpleNode node)) {
                continue;
            }

            foreach (SimpleEdge edge in node.outgoingEdges) {
                if (IsFree(edge.destinationNode.pos, body) && !_seen.ContainsKey(edge.destinationNode.pos)) {
                    parts.Add(Fill(edge.destinationNode, parts.Count, body, people));
                }
            }
        }

        // Запертой считается любая часть, кроме самой большой
        int biggest = parts.Count == 0 ? 0 : parts.Max(p => p.size);
        if (parts.Count > 1 && parts.Where(p => p.size < OpenSize).OrderByDescending(p => p.size).Skip(biggest < OpenSize ? 1 : 0).Any(p => p.hasPeople)) {
            return true;
        }

        int open = parts.FindIndex(p => p.size == biggest);
        return _furniture.Any(f => f != null && IsCutOff(f, body, cell => !_seen.TryGetValue(cell, out int part) || part == open || parts[part].size >= OpenSize));
    }

    // Подойти можно было, а с новой мебелью станет нельзя
    private bool IsCutOff(GridObject furniture, HashSet<int3> body, Func<int3, bool> isOpen) {
        List<int3> sides = GetSides(furniture).Where(c => _map.Graph.TryGetNode(c, out SimpleNode _) && !_map.IsPlannedObstacle(c)).ToList();
        return sides.Any(c => body.Contains(c) || _seen.ContainsKey(c)) && !sides.Any(c => !body.Contains(c) && isOpen(c));
    }

    private static IEnumerable<int3> GetSides(GridObject furniture) {
        HashSet<int3> own = furniture.GetObjectPositions().Select(p => new int3(Mathf.RoundToInt(p.x), Mathf.RoundToInt(p.y), 0)).ToHashSet();
        return own.SelectMany(c => new[] { new int3(c.x - 1, c.y, 0), new int3(c.x + 1, c.y, 0), new int3(c.x, c.y - 1, 0), new int3(c.x, c.y + 1, 0) }).Where(c => !own.Contains(c));
    }

    private (int size, bool hasPeople) Fill(SimpleNode start, int part, HashSet<int3> body, HashSet<int3> people) {
        _queue.Clear();
        _queue.Enqueue(start);
        _seen[start.pos] = part;
        int size = 0;
        bool hasPeople = false;
        while (_queue.Count > 0 && size < OpenSize) {
            SimpleNode node = _queue.Dequeue();
            size++;
            hasPeople |= people.Contains(node.pos);
            foreach (SimpleEdge edge in node.outgoingEdges) {
                int3 next = edge.destinationNode.pos;
                if (!IsFree(next, body)) {
                    continue;
                }

                if (_seen.TryGetValue(next, out int other)) {
                    // Вышли туда, где уже были: та часть открытая, раз её не обошли целиком
                    size = other == part ? size : OpenSize;
                    continue;
                }

                _seen[next] = part;
                _queue.Enqueue(edge.destinationNode);
            }
        }

        return (size, hasPeople);
    }

    private bool IsFree(int3 cell, HashSet<int3> body) => !body.Contains(cell) && !_map.IsPlannedObstacle(cell);
}
