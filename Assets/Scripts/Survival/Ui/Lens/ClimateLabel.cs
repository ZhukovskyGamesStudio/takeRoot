using TMPro;
using UnityEngine;

namespace Survival {
    // Число в комнате и значки рас, которым в ней удобно
    public class ClimateLabel {
        private const int SmallRoom = 9;
        private const float FontSize = 14f, SmallFontSize = 9f, IconScale = 4f;

        private readonly GameObject _root;
        private readonly TextMeshPro _text, _shadow;
        private readonly SpriteRenderer _plants, _robots;
        private float _scale = 1f;

        public ClimateLabel(Transform parent, SurvivalUiConfig config, int order) {
            _root = new GameObject("Label");
            _root.transform.SetParent(parent, false);
            _shadow = CreateText(config, order, new Color(0.05f, 0.06f, 0.09f), new Vector2(0.07f, -0.07f));
            _text = CreateText(config, order + 1, Color.white, Vector2.zero);
            _plants = CreateIcon(config, config.GetRaceIcon(Race.Plants), order + 1);
            _robots = CreateIcon(config, config.GetRaceIcon(Race.Robots), order + 1);
        }

        public void SetActive(bool isActive) => _root.SetActive(isActive);

        public void Place(Vector2 center, int cells) {
            _root.transform.position = center;
            bool isSmall = cells < SmallRoom;
            _text.fontSize = _shadow.fontSize = isSmall ? SmallFontSize : FontSize;
            _scale = isSmall ? 0.5f : 1f;
        }

        public void Show(string text, bool isGoodForPlants, bool isGoodForRobots) {
            const float gap = 0.55f, below = -1.05f;
            _text.text = _shadow.text = text;
            _plants.enabled = isGoodForPlants;
            _robots.enabled = isGoodForRobots;
            float shift = isGoodForPlants && isGoodForRobots ? gap : 0f;
            _plants.transform.localPosition = new Vector3(-shift, below) * _scale;
            _robots.transform.localPosition = new Vector3(shift, below) * _scale;
            _plants.transform.localScale = _robots.transform.localScale = Vector3.one * (IconScale * _scale);
        }

        private TextMeshPro CreateText(SurvivalUiConfig config, int order, Color color, Vector2 shift) {
            TextMeshPro text = new GameObject("Text").AddComponent<TextMeshPro>();
            text.transform.SetParent(_root.transform, false);
            text.transform.localPosition = shift;
            text.font = config.Font;
            text.color = color;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.sortingOrder = order;
            return text;
        }

        private SpriteRenderer CreateIcon(SurvivalUiConfig config, Sprite sprite, int order) {
            SpriteRenderer icon = new GameObject("Icon").AddComponent<SpriteRenderer>();
            icon.transform.SetParent(_root.transform, false);
            icon.sprite = sprite;
            icon.sharedMaterial = config.LensMaterial;
            icon.sortingOrder = order;
            return icon;
        }
    }
}
