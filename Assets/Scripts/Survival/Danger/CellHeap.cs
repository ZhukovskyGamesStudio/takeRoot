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
                if (_items[parent].key <= key) {
                    break;
                }

                _items[index] = _items[parent];
                index = parent;
            }

            _items[index] = (cell, key);
        }

        public int Pop(out float key) {
            (int top, float topKey) = _items[0];
            key = topKey;
            (int cell, float key) last = _items[^1];
            _items.RemoveAt(_items.Count - 1);
            if (_items.Count == 0) {
                return top;
            }

            int index = 0;
            while (true) {
                int child = index * 2 + 1;
                if (child + 1 < _items.Count && _items[child + 1].key < _items[child].key) {
                    child++;
                }

                if (child >= _items.Count || last.key <= _items[child].key) {
                    break;
                }

                _items[index] = _items[child];
                index = child;
            }

            _items[index] = last;
            return top;
        }
    }
}
