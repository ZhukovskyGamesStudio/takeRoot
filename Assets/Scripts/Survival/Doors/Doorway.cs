using UnityEngine;

namespace Survival {
    // Пустой косяк на месте двери. Гаснет вместе со срезанной стеной, как наличник
    public static class Doorway {
        public static void Create(DoorTable table, Vector3 position, SpriteRenderer like, Transform parent) {
            // У обычной двери наличник стоит и при целом полотне, поэтому своего рисунка у неё нет
            if (table == null || table.Frame == null) {
                return;
            }

            GameObject doorway = new("Doorway");
            doorway.transform.SetParent(parent, false);
            doorway.transform.position = position;
            SpriteRenderer view = Object.Instantiate(like, doorway.transform);
            foreach (Transform child in view.transform) {
                Object.Destroy(child.gameObject);
            }

            view.name = "View";
            view.sprite = table.Frame;
            view.transform.position = like.transform.position;
            doorway.AddComponent<WallDecor>().Init(Mathf.RoundToInt(table.Frame.bounds.size.x), null);
        }
    }
}
