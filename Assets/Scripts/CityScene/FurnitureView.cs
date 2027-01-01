using UnityEngine;

namespace LevelGeneration {
    // Предметы нарисованы для одной стены. Для противоположной рисунок отражается по горизонтали:
    // это те же пиксели, только справа налево
    public static class FurnitureView {
        private const string ViewName = "View";

        public static void SetSprite(Component spawned, Sprite sprite) {
            Transform view = spawned.transform.Find(ViewName);
            if (sprite != null && view != null && view.TryGetComponent(out SpriteRenderer renderer)) {
                renderer.sprite = sprite;
            }
        }

        // Рисунок шириной width клеток отражается на месте
        public static void Mirror(GridObject gridObject, int width) {
            float center = gridObject.transform.position.x + (width - 1) / 2f;
            foreach (SpriteRenderer renderer in gridObject.GetComponentsInChildren<SpriteRenderer>(true)) {
                renderer.flipX = !renderer.flipX;
                Vector3 position = renderer.transform.position;
                position.x = 2f * center - position.x;
                renderer.transform.position = position;
            }
        }

        public static void Shift(GridObject gridObject, float shift, float lift) {
            Transform view = gridObject.transform.Find(ViewName);
            if ((shift != 0f || lift != 0f) && view != null) {
                view.position += new Vector3(shift, lift);
            }
        }

        public static void Align(GridObject gridObject, FurniturePlan item, int width) {
            Transform view = gridObject.transform.Find(ViewName);
            if (view == null || !item.IsMirrored && item.Wall != Side.East && item.Wall != Side.West) {
                return;
            }

            SpriteRenderer[] renderers = view.GetComponentsInChildren<SpriteRenderer>(true);
            if (item.IsMirrored) {
                foreach (SpriteRenderer renderer in renderers) {
                    renderer.flipX = !renderer.flipX;
                }
            }

            if (!SpriteOpaqueBounds.TryGetWorldBounds(renderers, out Rect drawn)) {
                return;
            }

            // Спинкой вплотную к стене, без щели
            float left = gridObject.transform.position.x - 0.5f;
            bool isAlignedRight = item.Wall == Side.East || item.Wall != Side.West && item.IsMirrored;
            float shift = isAlignedRight ? left + width - drawn.xMax : left - drawn.xMin;
            view.position += new Vector3(shift, 0f);
        }
    }
}
