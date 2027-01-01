using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Survival {
    public static class UiExtensions {
        // Без рисунка место пустует, а не белеет квадратом
        public static void SetIcon(this Image image, Sprite sprite) {
            image.sprite = sprite;
            image.enabled = sprite != null;
        }

        public static void SetText(this TMP_Text text, string value, Color color) {
            text.text = value;
            text.color = color;
        }

        // Рисунок внутри квадрата: увеличиваем и уменьшаем только в целое число раз, иначе пиксели разной ширины
        public static void SetPixelIcon(this Image image, Sprite sprite, float box) {
            image.SetIcon(sprite);
            if (sprite == null) {
                return;
            }

            float scale = box / Mathf.Max(sprite.rect.width, sprite.rect.height);
            image.rectTransform.sizeDelta = sprite.rect.size * (scale >= 1f ? Mathf.Floor(scale) : 1f / Mathf.Ceil(1f / scale));
        }

        public static string ToDegrees(this float value) => ToSigned(value) + " C";

        public static string ToSigned(this float value) {
            int rounded = Mathf.RoundToInt(value);
            return rounded == 0 ? "0" : rounded > 0 ? "+" + rounded : "-" + -rounded;
        }
    }
}
