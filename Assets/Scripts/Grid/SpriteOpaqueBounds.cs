using System.Collections.Generic;
using UnityEngine;

// Прямоугольник, который в спрайте реально занимает рисунок: без пустых полей и полупрозрачной тени
public static class SpriteOpaqueBounds {
    private const byte OpaqueAlpha = 200;

    private static readonly Dictionary<Sprite, Rect> Cache = new();

    // В локальных координатах спрайта, относительно его опорной точки
    public static Rect Get(Sprite sprite) {
        if (!Cache.TryGetValue(sprite, out Rect bounds)) {
            bounds = Find(sprite);
            Cache[sprite] = bounds;
        }

        return bounds;
    }

    // Общий прямоугольник рисунков в мировых координатах
    public static bool TryGetWorldBounds(IEnumerable<SpriteRenderer> renderers, out Rect result) {
        result = default;
        bool isFound = false;
        foreach (SpriteRenderer renderer in renderers) {
            if (renderer.sprite == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy || renderer.color.a < 0.5f) {
                continue;
            }

            Rect local = Get(renderer.sprite);
            if (local.width <= 0) {
                continue;
            }

            if (renderer.flipX) {
                local.x = -local.xMax;
            }

            if (renderer.flipY) {
                local.y = -local.yMax;
            }

            foreach (Vector2 corner in new[] { local.min, local.max, new Vector2(local.xMin, local.yMax), new Vector2(local.xMax, local.yMin) }) {
                Vector2 point = renderer.transform.TransformPoint(corner);
                if (!isFound) {
                    result = new Rect(point, Vector2.zero);
                    isFound = true;
                }

                result = Rect.MinMaxRect(Mathf.Min(result.xMin, point.x), Mathf.Min(result.yMin, point.y),
                    Mathf.Max(result.xMax, point.x), Mathf.Max(result.yMax, point.y));
            }
        }

        return isFound;
    }

    private static Rect Find(Sprite sprite) {
        Rect area = sprite.textureRect;
        int width = Mathf.RoundToInt(area.width), height = Mathf.RoundToInt(area.height);
        Color32[] pixels = ReadPixels(sprite.texture, area, width, height);

        int minX = width, minY = height, maxX = -1, maxY = -1;
        for (int y = 0; y < height; y++) {
            for (int x = 0; x < width; x++) {
                if (pixels[y * width + x].a < OpaqueAlpha) {
                    continue;
                }

                minX = Mathf.Min(minX, x);
                maxX = Mathf.Max(maxX, x);
                minY = Mathf.Min(minY, y);
                maxY = Mathf.Max(maxY, y);
            }
        }

        if (maxX < 0) {
            return default;
        }

        Vector2 origin = sprite.textureRectOffset - sprite.pivot;
        return new Rect((origin + new Vector2(minX, minY)) / sprite.pixelsPerUnit,
            new Vector2(maxX - minX + 1, maxY - minY + 1) / sprite.pixelsPerUnit);
    }

    // Текстуры импортированы без доступа на чтение, поэтому читаем их через видеокарту
    private static Color32[] ReadPixels(Texture2D texture, Rect area, int width, int height) {
        RenderTexture buffer = RenderTexture.GetTemporary(texture.width, texture.height, 0, RenderTextureFormat.ARGB32);
        RenderTexture previous = RenderTexture.active;
        Graphics.Blit(texture, buffer);
        RenderTexture.active = buffer;
        Texture2D copy = new(width, height, TextureFormat.RGBA32, false);
        copy.ReadPixels(new Rect(area.x, area.y, width, height), 0, 0);
        RenderTexture.active = previous;
        RenderTexture.ReleaseTemporary(buffer);
        Color32[] pixels = copy.GetPixels32();
        Object.Destroy(copy);
        return pixels;
    }
}
