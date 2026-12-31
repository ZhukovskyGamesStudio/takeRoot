using System.Collections.Generic;

public class SimpleNode {
    public readonly int3 pos;

    public List<SimpleEdge> outgoingEdges;

    // Номер области в MapRegions
    public int Region = -1;

    // Дорога до клетки в поиске AStar с номером Search
    public int Search;
    public float Cost, Estimate;
    public SimpleNode From;

    public SimpleNode(int3 pos) {
        this.pos = pos;
        outgoingEdges = new List<SimpleEdge>();
    }
}