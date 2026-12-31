using System;

// Клетки в порядке обхода: сначала те, через которые дорога короче, а из равных — найденная раньше.
// Свой массив, а не List: через него проходят десятки тысяч клеток за поиск
public class NodeHeap {
    private struct Item {
        public SimpleNode Node;
        public float Estimate;
        public int Order;
    }

    private Item[] _items = new Item[1024];
    private int _order;

    public int Count { get; private set; }

    public void Clear() {
        Count = 0;
        _order = 0;
    }

    public void Push(SimpleNode node, float estimate) {
        if (Count == _items.Length) {
            Array.Resize(ref _items, Count * 2);
        }

        Item[] items = _items;
        int index = Count++;
        // У новой клетки номер самый большой: выше неё остаются все равные
        while (index > 0) {
            int parent = (index - 1) / 2;
            if (items[parent].Estimate <= estimate) {
                break;
            }

            items[index] = items[parent];
            index = parent;
        }

        items[index] = new Item { Node = node, Estimate = estimate, Order = _order++ };
    }

    public SimpleNode Pop(out float estimate) {
        Item[] items = _items;
        SimpleNode node = items[0].Node;
        estimate = items[0].Estimate;
        int count = --Count;
        Item last = items[count];
        int index = 0;
        while (true) {
            int child = index * 2 + 1;
            if (child >= count) {
                break;
            }

            if (child + 1 < count && IsBefore(ref items[child + 1], ref items[child])) {
                child++;
            }

            if (!IsBefore(ref items[child], ref last)) {
                break;
            }

            items[index] = items[child];
            index = child;
        }

        items[index] = last;
        return node;
    }

    private static bool IsBefore(ref Item a, ref Item b) => a.Estimate < b.Estimate || a.Estimate == b.Estimate && a.Order < b.Order;
}
