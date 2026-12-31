using System.Collections.Generic;

// Клетки в порядке обхода: сначала те, через которые дорога короче, а из равных — найденная раньше
public class NodeHeap {
    private readonly List<(SimpleNode node, float estimate, int order)> _items = new();
    private int _order;

    public int Count => _items.Count;

    public void Clear() {
        _items.Clear();
        _order = 0;
    }

    public void Push(SimpleNode node, float estimate) {
        (SimpleNode node, float estimate, int order) item = (node, estimate, _order++);
        _items.Add(item);
        int index = _items.Count - 1;
        while (index > 0 && IsBefore(item, _items[(index - 1) / 2])) {
            _items[index] = _items[(index - 1) / 2];
            index = (index - 1) / 2;
        }

        _items[index] = item;
    }

    public (SimpleNode node, float estimate) Pop() {
        (SimpleNode node, float estimate, int _) = _items[0];
        (SimpleNode node, float estimate, int order) last = _items[^1];
        _items.RemoveAt(_items.Count - 1);
        if (_items.Count == 0) {
            return (node, estimate);
        }

        int index = 0;
        while (true) {
            int child = index * 2 + 1;
            if (child + 1 < _items.Count && IsBefore(_items[child + 1], _items[child])) {
                child++;
            }

            if (child >= _items.Count || !IsBefore(_items[child], last)) {
                break;
            }

            _items[index] = _items[child];
            index = child;
        }

        _items[index] = last;
        return (node, estimate);
    }

    private static bool IsBefore((SimpleNode node, float estimate, int order) a, (SimpleNode node, float estimate, int order) b) {
        return a.estimate < b.estimate || a.estimate == b.estimate && a.order < b.order;
    }
}
