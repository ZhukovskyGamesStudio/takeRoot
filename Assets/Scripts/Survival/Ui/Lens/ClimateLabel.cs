using TMPro;
using UnityEngine;

namespace Survival {
    // Число в комнате и значки рас, которым в ней удобно
    public class ClimateLabel {
        private const int SmallRoom = 9;
        private const float FontSize = 8f, SmallFontSize = 6f, IconSize = 0.7f, Gap = 0.15f, ShadowShift = 0.05f;

        private readonly GameObject _root;
        private readonly TextMeshPro _text, _shadow;
        private readonly SpriteRenderer _plants, _robots;
        private float _scale = 1f;

        public ClimateLabel(Transform parent, SurvivalUiConfig config, int order) {
            _root = new GameObject("Label");
            _root.transform.SetParent(parent, false);
            _shadow = CreateText(config, order, new Color(0.05f, 0.06f, 0.09f));
            _text = CreateText(config, order + 1, Color.white);
            _plants = CreateIcon(config, config.GetRaceIcon(Race.Plants), order + 1);
            _robots = CreateIcon(config, config.GetRaceIcon(Race.Robots), order + 1);
        }

        public void SetActive(bool isActive) => _root.SetActive(isActive);

        public void Place(Vector2 center, int cells) {
            _root.transform.position = center;
            bool isSmall = cells < SmallRoom;
            _text.fontSize = _shadow.fontSize = isSmall ? SmallFontSize : FontSize;
            _scale = isSmall ? SmallFontSize / FontSize : 1f;
        }

        public void Show(string text, bool isGoodForPlants, bool isGoodForRobots) {
            _text.text = _shadow.text = text;
            _plants.enabled = isGoodForPlants;
            _robots.enabled = isGoodForRobots;
            // Число и значки в одну строку, вместе по середине комнаты
            float size = IconSize * _scale, width = _text.GetPreferredValues(text).x, icons = (size + Gap) * ((isGoodForPlants ? 1 : 0) + (isGoodForRobots ? 1 : 0));
            float x = -icons / 2f;
            _text.transform.localPosition = new Vector3(x, 0f);
            _shadow.transform.localPosition = new Vector3(x + ShadowShift, -ShadowShift);
            x += width / 2f + Gap + size / 2f;
            if (isGoodForPlants) {
                Put(_plants, x, size);
                x += size + Gap;
            }

            if (isGoodForRobots) {
                Put(_robots, x, size);
            }
        }

        // Значки рас нарисованы с разным числом пикселей на клетку
        private static void Put(SpriteRenderer icon, float x, float size) {
            icon.transform.localPosition = new Vector3(x, 0f);
            icon.transform.localScale = Vector3.one * (size / icon.sprite.bounds.size.y);
        }

        private TextMeshPro CreateText(SurvivalUiConfig config, int order, Color color) {
            TextMeshPro text = new GameObject("Text").AddComponent<TextMeshPro>();
            text.transform.SetParent(_root.transform, false);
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
