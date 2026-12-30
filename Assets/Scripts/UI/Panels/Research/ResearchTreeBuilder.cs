using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Раскладывает дерево исследований по столбцам и строкам из конфига: полоса на каждую ветку, линии от узла к узлу
public class ResearchTreeBuilder {
    private const float StepX = 206f, StepY = 138f, Width = 150f, Margin = 34f, HeaderWidth = 40f;
    private const float LineWidth = 4f, LineSpread = 7f;

    private static readonly Dictionary<ResearchBranch, (Color color, string title)> Branches = new() {
        { ResearchBranch.Plants, (new Color(0.45f, 0.75f, 0.35f), "растения") },
        { ResearchBranch.Common, (new Color(0.85f, 0.7f, 0.35f), "вместе") },
        { ResearchBranch.Robots, (new Color(0.4f, 0.65f, 0.9f), "роботы") }
    };

    private readonly RectTransform _content;
    private readonly TMP_FontAsset _font;

    public ResearchTreeBuilder(RectTransform content, TMP_FontAsset font) {
        _content = content;
        _font = font;
    }

    // Возвращает узлы, которые видно в дереве
    public List<ResearchView> Build(List<ResearchView> prefabs, IEnumerable<ResearchData> researches) {
        List<ResearchData> shown = researches.Where(r => !r.IsDisabled).ToList();
        foreach (Transform child in _content) {
            child.gameObject.SetActive(false);
        }

        _content.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, HeaderWidth + Margin * 2f + shown.Max(r => r.Cell.x) * StepX + Width);
        _content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Margin + (shown.Max(r => r.Cell.y) + 1) * StepY);
        foreach (IGrouping<ResearchBranch, ResearchData> branch in shown.GroupBy(r => r.Branch)) {
            AddBand(branch.Key, branch.Min(r => r.Cell.y), branch.Max(r => r.Cell.y));
        }

        Dictionary<Research, ResearchData> byId = shown.ToDictionary(r => r.Id);
        foreach (ResearchData research in shown) {
            foreach (Research requirement in research.Requirements.Where(byId.ContainsKey)) {
                AddLine(byId[requirement], research);
            }
        }

        List<ResearchView> views = shown.Select(r => prefabs.Find(p => p.Id == r.Id) ?? Clone(prefabs[0], r.Id)).ToList();
        for (int i = 0; i < views.Count; i++) {
            Place(views[i], shown[i]);
        }

        return views;
    }

    private ResearchView Clone(ResearchView prefab, Research id) {
        ResearchView view = Object.Instantiate(prefab, _content);
        view.SetId(id);
        return view;
    }

    private static void Place(ResearchView view, ResearchData research) {
        RectTransform rect = (RectTransform)view.transform;
        view.gameObject.SetActive(true);
        rect.SetAsLastSibling();
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 0.5f);
        rect.anchoredPosition = GetLeft(research);
    }

    // Середина левого края узла
    private static Vector2 GetLeft(ResearchData research) {
        return new Vector2(HeaderWidth + Margin + research.Cell.x * StepX, -(Margin / 2f + (research.Cell.y + 0.5f) * StepY));
    }

    private void AddBand(ResearchBranch branch, int top, int bottom) {
        (Color color, string title) = Branches[branch];
        RectTransform band = AddImage("Band", new Color(color.r, color.g, color.b, 0.1f));
        band.anchorMin = new Vector2(0f, 1f);
        band.anchorMax = Vector2.one;
        band.pivot = new Vector2(0.5f, 1f);
        band.sizeDelta = new Vector2(0f, (bottom - top + 1) * StepY - LineWidth * 2f);
        band.anchoredPosition = new Vector2(0f, -(Margin / 2f + top * StepY + LineWidth));

        TextMeshProUGUI text = new GameObject("Title").AddComponent<TextMeshProUGUI>();
        RectTransform rect = text.rectTransform;
        rect.SetParent(band, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 0.5f);
        rect.sizeDelta = new Vector2(band.sizeDelta.y, HeaderWidth);
        rect.anchoredPosition = new Vector2(HeaderWidth / 2f + 4f, 0f);
        rect.localRotation = Quaternion.Euler(0f, 0f, 90f);
        text.font = _font;
        text.fontSize = 26f;
        text.color = color;
        text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false;
        text.SetLocalized(title);
    }

    // Из правого края, вниз или вверх в промежутке между столбцами и дальше по строке потомка
    private void AddLine(ResearchData from, ResearchData to) {
        Color color = Branches[from.Branch].color;
        Vector2 start = GetLeft(from) + Vector2.right * Width, end = GetLeft(to);
        // Линии от разных узлов не сливаются в одну
        float x = start.x + (StepX - Width) / 2f + (from.Cell.y % 5 - 2) * LineSpread;
        AddSegment(start, new Vector2(x, start.y), color);
        AddSegment(new Vector2(x, start.y), new Vector2(x, end.y), color);
        AddSegment(new Vector2(x, end.y), end, color);
    }

    private void AddSegment(Vector2 a, Vector2 b, Color color) {
        RectTransform line = AddImage("Line", color);
        line.anchorMin = line.anchorMax = new Vector2(0f, 1f);
        line.anchoredPosition = (a + b) / 2f;
        line.sizeDelta = new Vector2(Mathf.Abs(a.x - b.x) + LineWidth, Mathf.Abs(a.y - b.y) + LineWidth);
    }

    private RectTransform AddImage(string name, Color color) {
        Image image = new GameObject(name).AddComponent<Image>();
        image.transform.SetParent(_content, false);
        image.color = color;
        image.raycastTarget = false;
        return image.rectTransform;
    }
}
