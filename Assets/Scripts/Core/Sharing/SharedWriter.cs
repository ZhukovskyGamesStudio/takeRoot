using System.IO;
using UnityEngine;

public class SharedWriter : BinaryWriter {
    public SharedWriter() : base(new MemoryStream()) { }

    public void Write(Vector2Int cell) {
        Write((short)cell.x);
        Write((short)cell.y);
    }

    public void Write(Vector2 position) {
        Write(position.x);
        Write(position.y);
    }

    // Дробное с точностью до доли: без округления значение менялось бы каждый раз и слалось без остановки
    public void WriteRounded(float value, float step) {
        Write(Mathf.RoundToInt(value / step));
    }

    public byte[] Take() {
        MemoryStream stream = (MemoryStream)BaseStream;
        byte[] data = stream.ToArray();
        stream.SetLength(0);
        return data;
    }
}
