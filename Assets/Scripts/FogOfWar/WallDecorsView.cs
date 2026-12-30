using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Окна и наличники просвечивают, когда стена под ними срезана, а навесная мебель и картины пропадают
public class WallDecorsView {
    private readonly WallsView _walls;
    private readonly Dictionary<WallDecor, FadingRenderers> _decors = new();

    public WallDecorsView(WallsView walls) {
        _walls = walls;
    }

    public void FindDecors() {
        foreach (WallDecor removed in _decors.Keys.Where(d => d == null).ToList()) {
            _decors.Remove(removed);
        }

        foreach (WallDecor decor in Object.FindObjectsByType<WallDecor>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) {
            if (!decor.IsLow && !_decors.ContainsKey(decor)) {
                _decors[decor] = new FadingRenderers(decor.GetComponentsInChildren<SpriteRenderer>(true).Where(r => r != decor.Glow),
                    decor.IsHiddenWithWall ? 0f : FadingRenderers.GhostAlpha, decor.Line);
            }
        }
    }

    public void UpdateTransparency(IReadOnlyCollection<Vector2Int> settlers) {
        foreach ((WallDecor decor, FadingRenderers renderers) in _decors) {
            // Занавес снесли, а стены ещё не пересчитаны
            if (decor == null) {
                continue;
            }

            if (decor.CellsBehind is { } behind) {
                renderers.IsTransparent = settlers.Any(behind.Contains);
                continue;
            }

            renderers.IsTransparent = decor.GetWallCells().Any(c => !_walls.IsFull(c));
            if (!decor.IsWindow && !decor.IsHiddenWithWall) {
                renderers.SetVisible(!_walls.IsDoorCovered(decor.GetWallCells()));
            }
        }
    }

    public void Animate() {
        foreach (FadingRenderers renderers in _decors.Values) {
            renderers.Animate();
        }
    }
}
