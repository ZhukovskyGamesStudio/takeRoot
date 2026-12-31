using System.Collections.Generic;
using UnityEngine;

public class SimpleGraph {
    private Dictionary<int3, SimpleNode> _nodesMap = new();
    public Dictionary<int3, SimpleNode> NodesMap => _nodesMap;

    public void SetNode(int3 pos) {
        if (_nodesMap.TryGetValue(pos, out SimpleNode node)) {
            return;
        }

        SimpleNode newNode = new(pos) { };
        _nodesMap.Add(pos, newNode);
    }

    public void RemoveNode(int3 pos) {
        if (!_nodesMap.Remove(pos, out SimpleNode node)) {
            return;
        }

        foreach (SimpleEdge edge in node.outgoingEdges) {
            edge.destinationNode.outgoingEdges.RemoveAll(e => e.destinationNode == node);
        }
    }

    public void SetEdge(int3 start, int3 dest, float weight, bool isUndirected) {
        if (_nodesMap.TryGetValue(start, out SimpleNode startNode)) {
            if (_nodesMap.TryGetValue(dest, out SimpleNode destNode)) {
                SimpleEdge existingEdge = FindEdge(startNode, destNode);
                if (existingEdge != null) {
                    existingEdge.weight = weight;
                } else {
                    SimpleEdge edge = new(startNode, destNode) {
                        weight = weight
                    };
                    startNode.outgoingEdges.Add(edge);
                }
            } else {
                Debug.LogWarning($"{dest.x}:{dest.y}:{dest.z} does not exist as destination node");
            }
        } else {
            Debug.LogWarning($"{start.x}:{start.y}:{start.z} does not exist as start node");
        }

        if (isUndirected) {
            SetEdge(dest, start, weight, false);
        }
    }

    // Без лямбды: при загрузке карты это сотни тысяч вызовов
    private static SimpleEdge FindEdge(SimpleNode from, SimpleNode to) {
        foreach (SimpleEdge edge in from.outgoingEdges) {
            if (edge.from == from && edge.destinationNode == to) {
                return edge;
            }
        }

        return null;
    }

    public bool TryGetNode(int3 pos, out SimpleNode node) {
        return _nodesMap.TryGetValue(pos, out node);
    }
}