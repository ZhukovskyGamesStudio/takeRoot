using UnityEngine;

namespace Survival {
    // Метка над берлогой: видна поверх крыш и тумана с первого дня
    public class DenMark : MonoBehaviour {
        private const int OrderAboveAll = 30000;
        private const float Height = 7f, Swing = 0.12f, PixelSize = 1f / 32f;

        private Vector2 _place;

        public static DenMark Create(Sprite sprite, Material material, Vector2 place) {
            GameObject body = new("DenMark");
            SpriteRenderer view = body.AddComponent<SpriteRenderer>();
            view.sprite = sprite;
            view.sharedMaterial = material;
            view.sortingOrder = OrderAboveAll;
            DenMark mark = body.AddComponent<DenMark>();
            mark._place = place;
            return mark;
        }

        private void Update() {
            float swing = Mathf.Round(Mathf.Sin(Time.unscaledTime * 2f) * Swing / PixelSize) * PixelSize;
            transform.position = _place + Vector2.up * (Height + swing);
        }
    }
}
