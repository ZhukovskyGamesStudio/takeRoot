using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Плавно делает рисунок полупрозрачным и обратно
public class FadingRenderers {
    public const float GhostAlpha = 0.4f;
    private const float FadeTime = 0.4f;

    private readonly SpriteRenderer[] _renderers;
    private readonly float _transparentAlpha;
    private float _alpha = 1f;
    private bool _isVisible = true;

    // Линия, у которой цвет записан в вершинах
    private readonly Mesh _line;

    public bool IsTransparent { get; set; }

    public FadingRenderers(IEnumerable<SpriteRenderer> renderers, float transparentAlpha = GhostAlpha, Mesh line = null) {
        _line = line;
        _transparentAlpha = transparentAlpha;
        _renderers = renderers.ToArray();
    }

    public void SetVisible(bool isVisible) {
        if (_isVisible == isVisible) {
            return;
        }

        _isVisible = isVisible;
        foreach (SpriteRenderer renderer in _renderers.Where(r => r != null)) {
            renderer.forceRenderingOff = !isVisible;
        }
    }

    // Возвращает, продолжается ли переход
    public bool Animate() {
        float target = IsTransparent ? _transparentAlpha : 1f;
        if (Mathf.Approximately(_alpha, target)) {
            return false;
        }

        _alpha = Mathf.MoveTowards(_alpha, target, Time.unscaledDeltaTime / FadeTime);
        foreach (SpriteRenderer renderer in _renderers) {
            if (renderer == null) {
                continue;
            }

            Color color = renderer.color;
            color.a = _alpha;
            renderer.color = color;
        }

        if (_line != null) {
            _line.colors = _line.colors.Select(c => new Color(c.r, c.g, c.b, _alpha)).ToArray();
        }

        return true;
    }
}
