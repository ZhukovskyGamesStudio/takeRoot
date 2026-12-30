using System.Collections.Generic;
using LevelGeneration;
using UnityEngine;

namespace Survival {
    // Вторая луна светит с другой стороны, и у всего на улице появляется вторая, бледная тень
    public class MoonShadows {
        // На земле и снегу, но под всем, что стоит
        private const int Order = -94;
        private const float HouseShadow = 1.4f;

        private static readonly int Strength = Shader.PropertyToID("_MoonShadow");

        private readonly Material _material;
        private readonly Transform _root;
        private readonly List<SpriteRenderer> _standing;
        private readonly DistrictPlan _plan;
        private GameObject _view;

        public MoonShadows(Material material, Transform root, List<SpriteRenderer> standing, DistrictPlan plan) {
            _material = material;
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
            foreach (SpriteRenderer source in _standing) {
                if (source != null && source.gameObject.activeInHierarchy && source.sprite != null) {
                    SpriteRenderer shadow = Add(source.sprite, source.transform.position, new Vector3(1f, 1f, source.sprite.bounds.min.y));
                    shadow.flipX = source.flipX;
                }
            }

            Texture2D white = Texture2D.whiteTexture;
            Sprite square = Sprite.Create(white, new Rect(0f, 0f, white.width, white.height), Vector2.zero, white.width, 0, SpriteMeshType.FullRect);
            foreach (PlacedHouse house in _plan.Houses) {
                foreach (RectInt block in house.Plan.GetBlocks()) {
                    Vector2 corner = block.position + house.Position - Vector2.one / 2f;
                    // Наклон тени уводит её влево от стены
                    Add(square, corner, new Vector3(HouseShadow, block.height / Lean, 0f));
                }
            }
        }

        // Столько клеток вверх проходит тень на клетку высоты, как в шейдере
        private const float Lean = 0.34f;

        private SpriteRenderer Add(Sprite sprite, Vector3 position, Vector3 scale) {
            SpriteRenderer shadow = new GameObject("Shadow").AddComponent<SpriteRenderer>();
            shadow.transform.SetParent(_view.transform, false);
            shadow.transform.position = new Vector3(position.x, position.y);
            shadow.transform.localScale = scale;
            shadow.sprite = sprite;
            shadow.sharedMaterial = _material;
            shadow.sortingOrder = Order;
            return shadow;
        }
    }
}
