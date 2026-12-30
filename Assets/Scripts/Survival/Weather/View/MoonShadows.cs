using System.Collections.Generic;
using System.Linq;
using LevelGeneration;
using UnityEngine;

namespace Survival {
    // Вторая луна светит с другой стороны, и у всего на улице появляется вторая, бледная тень
    public class MoonShadows {
        // На земле и снегу, но под всем, что стоит
        private const int Order = -94;
        // Насколько тень выходит влево: крыша свисает со стены, поэтому у дома она длиннее
        private const float HouseShadow = 2.2f, StoreyShadow = 0.5f, HedgeShadow = 0.9f, CarShadow = 0.9f;

        private static readonly int Strength = Shader.PropertyToID("_MoonShadow"), IsFlat = Shader.PropertyToID("_IsFlat");

        private readonly Material _material, _flat;
        private readonly Transform _root;
        private readonly List<SpriteRenderer> _standing;
        private readonly DistrictPlan _plan;
        private GameObject _view;

        public MoonShadows(Material material, Transform root, List<SpriteRenderer> standing, DistrictPlan plan) {
            _material = material;
            _flat = new Material(material);
            _flat.SetFloat(IsFlat, 1f);
            _root = root;
            _standing = standing;
            _plan = plan;
        }

        public void Show(float strength) {
            Shader.SetGlobalFloat(Strength, strength);
            if (strength > 0f && _view == null) {
                // Луна всходит раз в несколько дней: до неё тени никому не нужны
                Create();
            }

            if (_view != null && _view.activeSelf != strength > 0f) {
                _view.SetActive(strength > 0f);
            }
        }

        private void Create() {
            _view = new GameObject("MoonShadows");
            _view.transform.SetParent(_root, false);
            Texture2D white = Texture2D.whiteTexture;
            Sprite square = Sprite.Create(white, new Rect(0f, 0f, white.width, white.height), Vector2.zero, white.width, 0, SpriteMeshType.FullRect);
            foreach (SpriteRenderer source in _standing) {
                if (source == null || !source.gameObject.activeInHierarchy || source.sprite == null || source.sprite.name.StartsWith("bush")) {
                    continue;
                }

                if (source.sprite.name.StartsWith("car_")) {
                    // Машина на экране стоит вдоль, её рисунок не высота, а длина
                    Bounds car = source.bounds;
                    AddFlat(square, new Rect(car.min.x - CarShadow + 0.4f, car.min.y + 0.8f, car.size.x / 2f, car.size.y - 1.8f));
                    continue;
                }

                SpriteRenderer shadow = Add(source.sprite, source.transform.position, new Vector3(1f, 1f, source.sprite.bounds.min.y), _material);
                shadow.flipX = source.flipX;
            }

            // Изгородь из кустов, а тень у неё одна
            foreach (FurniturePlan bush in _plan.Objects.Where(o => o.Type == FurnitureType.Bush)) {
                RectInt area = bush.Footprint;
                AddFlat(square, new Rect(area.xMin - 0.5f - HedgeShadow, area.yMin - 0.3f, area.width, area.height));
            }

            foreach (PlacedHouse house in _plan.Houses) {
                foreach (RectInt block in house.Plan.GetBlocks()) {
                    Vector2 corner = block.position + house.Position - Vector2.one / 2f;
                    float length = HouseShadow + StoreyShadow * (house.Plan.AllStoreys.Count() - 1);
                    AddFlat(square, new Rect(corner.x - length, corner.y + 0.6f, length + 1f, block.height + house.Lift + WallsView.FULL_WALL_HEIGHT - 1f));
                }
            }
        }

        private void AddFlat(Sprite square, Rect area) {
            Add(square, area.position, new Vector3(area.width, area.height, 1f), _flat);
        }

        private SpriteRenderer Add(Sprite sprite, Vector3 position, Vector3 scale, Material material) {
            SpriteRenderer shadow = new GameObject("Shadow").AddComponent<SpriteRenderer>();
            shadow.transform.SetParent(_view.transform, false);
            shadow.transform.position = new Vector3(position.x, position.y);
            shadow.transform.localScale = scale;
            shadow.sprite = sprite;
            shadow.sharedMaterial = material;
            shadow.sortingOrder = Order;
            return shadow;
        }
    }
}
