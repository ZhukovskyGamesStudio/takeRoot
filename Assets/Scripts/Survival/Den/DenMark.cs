using UnityEngine;

namespace Survival {
    // Метка над берлогой: видна поверх крыш и тумана с первого дня
    public class DenMark : MonoBehaviour {
        private const int OrderAboveAll = 30000;
        // С дальнего плана метка крупнее, но всегда в целое число раз
        private const float HalfHeightPerScale = 9f;
        private const float Height = 7f, Swing = 0.12f, PixelSize = 1f / 32f;

        private Vector2 _place;
        private Camera _camera;

        public static DenMark Create(Sprite sprite, Material material, Vector2 place) {
            GameObject body = new("DenMark");
            SpriteRenderer view = body.AddComponent<SpriteRenderer>();
            view.sprite = sprite;
            view.sharedMaterial = material;
            view.sortingOrder = OrderAboveAll;
            DenMark mark = body.AddComponent<DenMark>();
            mark._place = place;
            mark._camera = Camera.main;
            return mark;
        }

        // Под открытой крышей видно самого хозяина
        public void SetVisible(bool isVisible) {
            gameObject.SetActive(isVisible);
        }

        private void Update() {
            transform.localScale = Vector3.one * Mathf.Max(1, Mathf.RoundToInt(_camera.orthographicSize / HalfHeightPerScale));
            float swing = Mathf.Round(Mathf.Sin(Time.unscaledTime * 2f) * Swing / PixelSize) * PixelSize;
            transform.position = _place + Vector2.up * (Height + swing);
        }
    }
}
