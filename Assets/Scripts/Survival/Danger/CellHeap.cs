using System.Collections.Generic;

namespace Survival {
    // Очередь клеток, ближняя к цели первой. Одна на все поиски, чтобы не выделять память
    public class CellHeap {
        private readonly List<(int cell, float key)> _items;

        public int Count => _items.Count;

        public CellHeap(int capacity) {
            _items = new List<(int cell, float key)>(capacity / 8);
        }

        public void Clear() {
            _items.Clear();
        }

        public void Push(int cell, float key) {
            _items.Add((cell, key));
            int index = _items.Count - 1;
            while (index > 0) {
                int parent = (index - 1) / 2;
                if (_items[parent].key <= _items[index].key) {
                    break;
                }

                (_items[parent], _items[index]) = (_items[index], _items[parent]);
                index = parent;
            }
        }

        public int Pop() {
            int top = _items[0].cell;
            _items[0] = _items[^1];
            _items.RemoveAt(_items.Count - 1);
            int index = 0;
            while (true) {
                int child = index * 2 + 1;
                if (child >= _items.Count) {
                    return top;
                }

                if (child + 1 < _items.Count && _items[child + 1].key < _items[child].key) {
                    child++;
                }

                if (_items[index].key <= _items[child].key) {
                    return top;
                }

                (_items[index], _items[child]) = (_items[child], _items[index]);
                index = child;
            }
        }
    }
}
