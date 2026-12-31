using System;

namespace Survival {
    // Очередь клеток, ближняя к цели первой. Одна на все поиски, чтобы не выделять память.
    // Свои массивы, а не List: через них проходят десятки тысяч клеток за поиск
    public class CellHeap {
        private int[] _cells;
        private float[] _keys;

        public int Count { get; private set; }

        public CellHeap(int capacity) {
            int size = Math.Max(16, capacity / 8);
            _cells = new int[size];
            _keys = new float[size];
        }

        public void Clear() {
            Count = 0;
        }

        public void Push(int cell, float key) {
            if (Count == _cells.Length) {
                Array.Resize(ref _cells, Count * 2);
                Array.Resize(ref _keys, Count * 2);
            }

            int[] cells = _cells;
            float[] keys = _keys;
            int index = Count++;
            while (index > 0) {
                int parent = (index - 1) / 2;
                if (keys[parent] <= key) {
                    break;
                }

                cells[index] = cells[parent];
                keys[index] = keys[parent];
                index = parent;
            }

            cells[index] = cell;
            keys[index] = key;
        }

        public int Pop(out float key) {
            int[] cells = _cells;
            float[] keys = _keys;
            int top = cells[0], count = --Count, cell = cells[count], index = 0;
            float last = keys[count];
            key = keys[0];
            while (true) {
                int child = index * 2 + 1;
                if (child >= count) {
                    break;
                }

                if (child + 1 < count && keys[child + 1] < keys[child]) {
                    child++;
                }

                if (last <= keys[child]) {
                    break;
                }

                cells[index] = cells[child];
                keys[index] = keys[child];
                index = child;
            }

            cells[index] = cell;
            keys[index] = last;
            return top;
        }
    }
}
