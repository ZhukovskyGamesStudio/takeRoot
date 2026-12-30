using UnityEngine;
using UnityEngine.Rendering;

namespace Survival {
    // Трещины на полотне. Гаснут и прячутся вместе с дверью, когда стену срезает
    public class DoorCrack : MonoBehaviour {
        private SpriteRenderer _door, _view;

        public static DoorCrack Create(SpriteRenderer door) {
            // Группа держит трещины сразу над полотном, но под тем, кто стоит перед дверью
            SortingGroup group = door.gameObject.AddComponent<SortingGroup>();
            group.sortingLayerID = door.sortingLayerID;
            group.sortingOrder = door.sortingOrder;

            DoorCrack crack = new GameObject("Crack").AddComponent<DoorCrack>();
            crack.transform.SetParent(door.transform, false);
            crack._door = door;
            crack._view = crack.gameObject.AddComponent<SpriteRenderer>();
            crack._view.sharedMaterial = door.sharedMaterial;
            crack._view.sortingLayerID = door.sortingLayerID;
            crack._view.sortingOrder = door.sortingOrder + 1;
            return crack;
        }

        public void Show(Sprite sprite) {
            _view.sprite = sprite;
            transform.localPosition = _door.sprite.bounds.center - sprite.bounds.center;
        }

        private void LateUpdate() {
            _view.forceRenderingOff = _door.forceRenderingOff;
            _view.color = _door.color;
        }
    }
}
