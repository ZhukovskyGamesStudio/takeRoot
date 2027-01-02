using LevelGeneration;
using UnityEngine;
using UnityEngine.UI;

// Контур квартала на карте города: квартал любой формы, поэтому рамка рисуется по его границе
public class BlockFrame {
    private readonly RectTransform _frame;
    private readonly RawImage _outline;
    private readonly int _metersPerPixel;
    private CityBlock _block;

    public BlockFrame(RectTransform frame, int metersPerPixel) {
        _frame = frame;
        _metersPerPixel = metersPerPixel;
        Color color = frame.GetComponentInChildren<Image>(true).color;
        // Прямые стороны рамки остались от квадратных клеток
        foreach (Transform side in frame) {
            side.gameObject.SetActive(false);
        }

        _outline = new GameObject("Outline", typeof(RectTransform)).AddComponent<RawImage>();
        _outline.transform.SetParent(frame, false);
        _outline.color = color;
        _outline.raycastTarget = false;
    }

    public void Hide() => _frame.gameObject.SetActive(false);

    // mapSize — размер всей карты города в пикселях
    public void Show(CityPlan city, CityBlock block, Vector2 mapSize) {
        _frame.gameObject.SetActive(true);
        if (_block == block) {
            return;
        }

        _block = block;
        RectInt area = GetArea(city, block);
        Object.Destroy(_outline.texture);
        _outline.texture = Draw(city, block, area);
        _outline.rectTransform.sizeDelta = _frame.sizeDelta = area.size;
        _frame.anchoredPosition = area.center - mapSize / 2f;
    }

    public void Clear() {
        _block = null;
        Object.Destroy(_outline.texture);
        Hide();
    }

    private RectInt GetArea(CityPlan city, CityBlock block) {
        int width = city.BlockMap.Width;
        Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
        for (int i = 0; i < city.BlockMap.Ids.Length; i++) {
            if (city.BlockMap.Ids[i] == block.Id) {
                Vector2 point = CityBlockMap.GetCenter(i, width);
                (min, max) = (Vector2.Min(min, point), Vector2.Max(max, point));
            }
        }

        // Контур идёт снаружи квартала
        const int around = 2;
        Vector2Int corner = Vector2Int.FloorToInt(min / _metersPerPixel) - Vector2Int.one * around;
        return new RectInt(corner, Vector2Int.CeilToInt(max / _metersPerPixel) + Vector2Int.one * around - corner);
    }

    private Texture2D Draw(CityPlan city, CityBlock block, RectInt area) {
        Color32[] pixels = new Color32[area.width * area.height];
        for (int i = 0; i < pixels.Length; i++) {
            Vector2Int pixel = area.position + new Vector2Int(i % area.width, i / area.width);
            bool isEdge = !IsInside(pixel) && (IsInside(pixel + Vector2Int.up) || IsInside(pixel + Vector2Int.down) || IsInside(pixel + Vector2Int.left) || IsInside(pixel + Vector2Int.right));
            pixels[i] = isEdge ? Color.white : Color.clear;
        }

        Texture2D texture = new(area.width, area.height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return texture;

        bool IsInside(Vector2Int pixel) => city.GetBlock(((Vector2)pixel + Vector2.one / 2f) * _metersPerPixel) == block;
    }
}
