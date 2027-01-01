using UnityEngine;

namespace Survival {
    // Квадрат карты с грязью: им и рисуют, и рассылают. В клетке ступень, вид и чей приказ её убрать
    public class FilthChunk {
        public const int Size = 16, MaxLevel = 3;
        private const int LevelBits = 2, KindShift = 2, OrderShift = 4, Mask = (1 << LevelBits) - 1;

        private readonly byte[] _cells = new byte[Size * Size];

        public Vector2Int Number { get; }

        // Растёт с каждым изменением рисунка: он перерисуется, когда попадёт в кадр
        public int Version { get; private set; } = 1;

        // Отличается от того, каким его сделал сид
        public bool IsChanged { get; set; }

        public FilthChunk(Vector2Int number) {
            Number = number;
        }

        public static Vector2Int GetNumber(Vector2Int cell) => new(Mathf.FloorToInt((float)cell.x / Size), Mathf.FloorToInt((float)cell.y / Size));

        public Vector2Int GetCell(int index) => Number * Size + new Vector2Int(index % Size, index / Size);
        private int GetIndex(Vector2Int cell) => cell.x - Number.x * Size + (cell.y - Number.y * Size) * Size;

        public int GetLevel(Vector2Int cell) => GetLevel(GetIndex(cell));
        public FilthKind GetKind(Vector2Int cell) => (FilthKind)(_cells[GetIndex(cell)] >> KindShift & Mask);
        public Race GetOrder(Vector2Int cell) => (Race)(_cells[GetIndex(cell)] >> OrderShift);

        // Возвращает, насколько грязнее стало. С чистой клетки приказ снимается сам
        public int Set(Vector2Int cell, int level, FilthKind kind, Race order) {
            int index = GetIndex(cell), old = GetLevel(index);
            _cells[index] = level == 0 ? (byte)0 : (byte)(level | (int)kind << KindShift | (int)order << OrderShift);
            Version++;
            return level - old;
        }

        private int GetLevel(int index) => _cells[index] & Mask;

        public void Write(SharedWriter writer) {
            int count = 0;
            foreach (byte value in _cells) {
                count += value != 0 ? 1 : 0;
            }

            writer.Write((short)count);
            for (int i = 0; i < _cells.Length; i++) {
                if (_cells[i] != 0) {
                    writer.Write((byte)i);
                    writer.Write(_cells[i]);
                }
            }
        }

        // onChanged получает каждую изменившуюся клетку и насколько в ней стало грязнее
        public void Read(SharedReader reader, System.Action<Vector2Int, int> onChanged) {
            int left = reader.ReadInt16(), next = left > 0 ? reader.ReadByte() : -1;
            for (int i = 0; i < _cells.Length; i++) {
                byte value = 0;
                if (i == next) {
                    value = reader.ReadByte();
                    next = --left > 0 ? reader.ReadByte() : -1;
                }

                if (_cells[i] != value) {
                    int old = GetLevel(i);
                    _cells[i] = value;
                    onChanged(GetCell(i), GetLevel(i) - old);
                }
            }

            Version++;
        }
    }
}
