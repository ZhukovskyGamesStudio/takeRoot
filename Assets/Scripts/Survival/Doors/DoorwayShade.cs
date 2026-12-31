using CodeBase.Services;
using UnityEngine;

namespace Survival {
    // Темнота в открытом проёме, пока дом закрыт крышей. Без неё пол за порогом похож на дощатую дверь,
    // а вошедший поселенец — на ползущего по ней вверх
    public class DoorwayShade : MonoBehaviour {
        private const float Interval = 0.2f;

        private SpriteRenderer _view;
        private IFogOfWarService _fog;
        private RectInt _behind;
        private float _nextCheck;

        public static void Create(Sprite sprite, Transform doorway, SpriteRenderer like) {
            if (sprite == null) {
                return;
            }

            GameObject shade = new("Shade");
            shade.transform.SetParent(doorway, false);
            SpriteRenderer view = shade.AddComponent<SpriteRenderer>();
            view.sharedMaterial = like.sharedMaterial;
            view.sortingLayerID = like.sortingLayerID;
            view.sortingOrder = like.sortingOrder;
            view.spriteSortPoint = SpriteSortPoint.Pivot;
            view.sprite = sprite;
            view.enabled = false;
            DoorwayShade result = shade.AddComponent<DoorwayShade>();
            result._view = view;
            Vector2Int cell = Vector2Int.RoundToInt(doorway.position);
            result._behind = new RectInt(cell.x, cell.y + 1, 2, WallsView.FULL_WALL_HEIGHT);
        }

        private void Update() {
            if (Time.unscaledTime < _nextCheck) {
                return;
            }

            _nextCheck = Time.unscaledTime + Interval;
            _fog ??= ServiceLocator.Container.Single<IFogOfWarService>();
            _view.enabled = _fog.IsCovered(_behind);
        }
    }
}
