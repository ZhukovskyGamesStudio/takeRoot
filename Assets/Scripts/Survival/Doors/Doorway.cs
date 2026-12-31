using UnityEngine;

namespace Survival {
    // Пустой косяк на месте двери. Гаснет вместе со срезанной стеной, как наличник.
    // С улицы за косяком темно: без темноты пол за порогом похож на дощатую дверь, а вошедший — на ползущего по ней вверх
    public static class Doorway {
        public static void Create(Sprite frame, Vector3 position, SpriteRenderer like, Transform parent, Sprite shade, bool isFromStreet) {
            GameObject doorway = new("Doorway");
            doorway.transform.SetParent(parent, false);
            doorway.transform.position = position;
            if (isFromStreet && shade != null) {
                AddShade(shade, doorway.transform, like);
            }

            if (frame == null) {
                return;
            }

            SpriteRenderer view = Object.Instantiate(like, doorway.transform);
            foreach (Transform child in view.transform) {
                Object.Destroy(child.gameObject);
            }

            view.name = "View";
            view.sprite = frame;
            // Опора у косяка и у полотна бывает разной, совпадать должны рисунки
            view.transform.position = like.transform.position + like.sprite.bounds.min - frame.bounds.min;
            doorway.AddComponent<WallDecor>().Init(Mathf.RoundToInt(frame.bounds.size.x), null, isFromStreet);
        }

        private static void AddShade(Sprite sprite, Transform doorway, SpriteRenderer like) {
            GameObject shade = new("Shade");
            shade.transform.SetParent(doorway.parent, false);
            shade.transform.position = doorway.position;
            SpriteRenderer view = shade.AddComponent<SpriteRenderer>();
            view.sharedMaterial = like.sharedMaterial;
            view.sortingLayerID = like.sortingLayerID;
            view.sortingOrder = like.sortingOrder;
            view.spriteSortPoint = SpriteSortPoint.Pivot;
            view.sprite = sprite;
            shade.AddComponent<WallDecor>().Init(Mathf.RoundToInt(sprite.bounds.size.x), null, true);
        }
    }
}
