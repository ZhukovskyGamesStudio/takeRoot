using UnityEngine;
using UnityEngine.Rendering;

// Отправляет в видеокарту только изменившиеся строки большой текстуры: карта со всеми этажами весит десятки мегабайт
public class RowsUploader<T> where T : struct {
    private readonly Texture2D _target;
    private readonly Texture2D _part;
    private readonly bool _canCopy;

    public RowsUploader(Texture2D target, int rows) {
        _target = target;
        _canCopy = (SystemInfo.copyTextureSupport & CopyTextureSupport.Basic) != 0;
        if (_canCopy) {
            _part = new Texture2D(target.width, Mathf.Min(rows, target.height), target.format, false, true);
        }
    }

    public void Upload(T[] pixels, int firstRow, int count) {
        if (!_canCopy) {
            _target.SetPixelData(pixels, 0);
            _target.Apply(false);
            return;
        }

        for (int row = firstRow; row < firstRow + count; row += _part.height) {
            // Последний кусок прижат к верхнему краю, чтобы не выйти за текстуру
            int start = Mathf.Min(row, _target.height - _part.height);
            _part.SetPixelData(pixels, 0, start * _target.width);
            _part.Apply(false);
            Graphics.CopyTexture(_part, 0, 0, 0, 0, _part.width, _part.height, _target, 0, 0, 0, start);
        }
    }

    public void Dispose() {
        if (_part != null) {
            Object.Destroy(_part);
        }
    }
}
