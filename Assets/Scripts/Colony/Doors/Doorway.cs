using UnityEngine;

namespace Survival {
    // Пустой косяк на месте двери. Гаснет вместе со срезанной стеной, как наличник.
    // С улицы за косяком темно: без темноты пол за порогом похож на дощатую дверь, а вошедший — на ползущего по ней вверх
    public static class Doorway {
        public static GameObject Create(Sprite frame, Vector3 position, SpriteRenderer like, Transform parent, Sprite shade, bool isFromStreet, DoorFrame edgeOn = null) {
            GameObject doorway = new("Doorway");
            doorway.transform.SetParent(parent, false);
            doorway.transform.position = position;
            if (isFromStreet && shade != null) {
                AddShade(shade, doorway.transform, like);
            }

            bool isEdgeOn = edgeOn != null;
            if (isEdgeOn) {
                AddDebris(edgeOn.Debris, doorway.transform, like);
            }

            if (frame == null) {
                return doorway;
            }

            SpriteRenderer view = Object.Instantiate(like, doorway.transform);
            foreach (Transform child in view.transform) {
                Object.Destroy(child.gameObject);
            }

            view.name = "View";
            view.sprite = frame;
            // Опора у косяка и у полотна бывает разной, совпадать должны рисунки
            view.transform.position = isEdgeOn ? like.transform.position : like.transform.position + like.sprite.bounds.min - frame.bounds.min;
            WallDecor decor = doorway.AddComponent<WallDecor>();
            decor.Init(isEdgeOn ? 1 : Mathf.RoundToInt(frame.bounds.size.x), null, isFromStreet);
            if (isEdgeOn) {
                // Над боковым проёмом стены нет, срезать нечего
                decor.CellsBehind = default(RectInt);
                doorway.AddComponent<EdgeDoorView>().Init(view, edgeOn.LowFrame, Vector2Int.RoundToInt(position) + Vector2Int.down);
            }

            return doorway;
        }

        // Лежит на полу и на крыльце, под ногами. Опора рисунка — наружная сторона стены
        private static void AddDebris(Sprite sprite, Transform doorway, SpriteRenderer like) {
            // Поверх крыльца и половика
            const int onFloor = -93;
            const float halfCell = 0.5f;
            GameObject debris = new("Debris");
            debris.transform.SetParent(doorway, false);
            debris.transform.localPosition = new Vector3(like.flipX ? -halfCell : halfCell, -halfCell);
            SpriteRenderer view = debris.AddComponent<SpriteRenderer>();
            view.sharedMaterial = like.sharedMaterial;
            view.sortingLayerID = like.sortingLayerID;
            view.sortingOrder = onFloor;
            view.sprite = sprite;
            view.flipX = like.flipX;
        }

        private static void AddShade(Sprite sprite, Transform doorway, SpriteRenderer like) {
            GameObject shade = new("Shade");
            shade.transform.SetParent(doorway, false);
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
