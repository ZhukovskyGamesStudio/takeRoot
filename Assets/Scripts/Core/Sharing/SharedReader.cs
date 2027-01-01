using System.IO;
using UnityEngine;

public class SharedReader : BinaryReader {
    // Прочитано не всё: предмет или поселенец, о котором речь, ещё не появился. Сервис прочитает то же самое позже
    public bool IsIncomplete { get; private set; }

    public SharedReader(byte[] data) : base(new MemoryStream(data)) { }

    public Vector2Int ReadCell() => new(ReadInt16(), ReadInt16());
    public Vector2 ReadPosition() => new(ReadSingle(), ReadSingle());
    public float ReadRounded(float step) => ReadInt32() * step;
    public void MarkIncomplete() => IsIncomplete = true;
}
