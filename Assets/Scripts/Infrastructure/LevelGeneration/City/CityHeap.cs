using System.Collections.Generic;

namespace LevelGeneration {
    // Очередь поиска пути: первым выходит номер с наименьшей ценой
    public class CityHeap {
        private readonly List<(float cost, int item)> _items = new();

        public int Count => _items.Count;

        public void Push(float cost, int item) {
            int index = _items.Count;
            _items.Add((cost, item));
            while (index > 0) {
                int parent = (index - 1) / 2;
                if (_items[parent].cost <= cost) {
                    break;
                }

                _items[index] = _items[parent];
                index = parent;
            }

            _items[index] = (cost, item);
        }

        public (float cost, int item) Pop() {
            (float cost, int item) first = _items[0], last = _items[^1];
            _items.RemoveAt(_items.Count - 1);
            int count = _items.Count, index = 0;
            if (count == 0) {
                return first;
            }

            while (true) {
                int child = index * 2 + 1;
                if (child >= count) {
                    break;
                }

                if (child + 1 < count && _items[child + 1].cost < _items[child].cost) {
                    child++;
                }

                if (_items[child].cost >= last.cost) {
                    break;
                }

                _items[index] = _items[child];
                index = child;
            }

            _items[index] = last;
            return first;
        }
    }
}
