using UnityEngine;

namespace Survival {
    // Пустой косяк на месте двери. Гаснет вместе со срезанной стеной, как наличник
    public static class Doorway {
        public static void Create(Sprite frame, Vector3 position, SpriteRenderer like, Transform parent, Sprite shade) {
            GameObject doorway = new("Doorway");
            doorway.transform.SetParent(parent, false);
            doorway.transform.position = position;
            DoorwayShade.Create(shade, doorway.transform, like);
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
            doorway.AddComponent<WallDecor>().Init(Mathf.RoundToInt(frame.bounds.size.x), null);
        }
    }
}
