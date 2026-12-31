using System.Collections.Generic;
using UnityEngine;

// Какие клетки сообщаются между собой. Ответ «дойти нельзя» без него стоил обхода всей карты,
// а при полусотне поселенцев и сотне приказов такой вопрос задают постоянно
public class MapRegions {
    private readonly SimpleGraph _graph;
    private readonly List<int> _parents = new();
    private readonly Queue<SimpleNode> _queue = new();
    private bool _isOutdated = true;

    // Клетки вокруг по кругу: чётные — соседи по сторонам, нечётные — по углам
    private static readonly Vector2Int[] Ring = {
        new(1, 0), new(1, 1), new(0, 1), new(-1, 1), new(-1, 0), new(-1, -1), new(0, -1), new(1, -1)
    };

    public MapRegions(SimpleGraph graph) {
        _graph = graph;
    }

    public bool AreConnected(int3 from, int3 to) {
        if (!_graph.NodesMap.TryGetValue(from, out SimpleNode start) || !_graph.NodesMap.TryGetValue(to, out SimpleNode end)) {
            return false;
        }

        return GetRegion(start) == GetRegion(end);
    }

    // −1, если по клетке не ходят. Номер годится до следующего изменения карты
    public int GetRegion(int3 pos) => _graph.NodesMap.TryGetValue(pos, out SimpleNode node) ? GetRegion(node) : -1;

    // Клетка освободилась, её связи уже добавлены: области вокруг сливаются
    public void Add(int3 pos) {
        if (_isOutdated) {
            return;
        }

        SimpleNode node = _graph.NodesMap[pos];
        node.Region = _parents.Count;
        _parents.Add(node.Region);
        foreach (SimpleEdge edge in node.outgoingEdges) {
            _parents[FindRoot(edge.destinationNode.Region)] = FindRoot(node.Region);
        }
    }

    // Зовётся до удаления клетки. Обычно она ничего не разделяет, и считать всё заново не нужно
    public void BeforeRemove(int3 pos) {
        if (_isOutdated || !_graph.NodesMap.TryGetValue(pos, out SimpleNode node)) {
            return;
        }

        _isOutdated = node.outgoingEdges.Count > 1 && MaySplit(pos, node);
    }

    private bool MaySplit(int3 pos, SimpleNode node) {
        int sides = 0, gaps = 0;
        for (int i = 0; i < Ring.Length; i++) {
            bool isFree = IsFree(pos, i);
            if (i % 2 == 0 && isFree) {
                sides++;
                // Между двумя соседними сторонами разрыв, если угол или следующая сторона заняты
                if (!IsFree(pos, i + 1) || !IsFree(pos, i + 2)) {
                    gaps++;
                }
            }
        }

        // Лишняя связь — это лестница на другой этаж
        return node.outgoingEdges.Count > sides || gaps > 1;
    }

    private bool IsFree(int3 pos, int ring) {
        Vector2Int shift = Ring[ring % Ring.Length];
        return _graph.NodesMap.ContainsKey(new int3(pos.x + shift.x, pos.y + shift.y, pos.z));
    }

    private int GetRegion(SimpleNode node) {
        if (_isOutdated) {
            Rebuild();
        }

        return FindRoot(node.Region);
    }

    private void Rebuild() {
        _isOutdated = false;
        _parents.Clear();
        foreach (SimpleNode node in _graph.NodesMap.Values) {
            node.Region = -1;
        }

        foreach (SimpleNode start in _graph.NodesMap.Values) {
            if (start.Region >= 0) {
                continue;
            }

            int region = _parents.Count;
            _parents.Add(region);
            start.Region = region;
            _queue.Enqueue(start);
            while (_queue.Count > 0) {
                foreach (SimpleEdge edge in _queue.Dequeue().outgoingEdges) {
                    if (edge.destinationNode.Region < 0) {
                        edge.destinationNode.Region = region;
                        _queue.Enqueue(edge.destinationNode);
                    }
                }
            }
        }
    }

    private int FindRoot(int region) {
        while (_parents[region] != region) {
            _parents[region] = _parents[_parents[region]];
            region = _parents[region];
        }

        return region;
    }
}
