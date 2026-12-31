using UnityEngine;

namespace Survival {
    // Несколько секунд показывает место цели поверх крыш и тумана: иначе камера приезжает в темноту
    public class GoalPing : MonoBehaviour {
        private const int OrderAboveAll = 30001;
        private const float Seconds = 6f, Height = 1f, Swing = 0.12f, PixelSize = 1f / 32f, HalfHeightPerScale = 9f;

        private Vector2 _place;
        private Camera _camera;
        private float _endTime;

        public static GoalPing Create(Sprite sprite, Material material) {
            GameObject body = new("GoalPing");
            SpriteRenderer view = body.AddComponent<SpriteRenderer>();
            view.sprite = sprite;
            view.sharedMaterial = material;
            view.sortingOrder = OrderAboveAll;
            GoalPing ping = body.AddComponent<GoalPing>();
            ping._camera = Camera.main;
            body.SetActive(false);
            return ping;
        }

        public void Show(Vector2 place) {
            _place = place;
            _endTime = Time.unscaledTime + Seconds;
            gameObject.SetActive(true);
        }

        private void Update() {
            if (Time.unscaledTime >= _endTime) {
                gameObject.SetActive(false);
                return;
            }

            transform.localScale = Vector3.one * Mathf.Max(1, Mathf.RoundToInt(_camera.orthographicSize / HalfHeightPerScale));
            float swing = Mathf.Round(Mathf.Sin(Time.unscaledTime * 4f) * Swing / PixelSize) * PixelSize;
            transform.position = _place + Vector2.up * (Height + swing);
        }
    }
}
