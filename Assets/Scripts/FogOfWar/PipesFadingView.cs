using System.Collections.Generic;
using UnityEngine;

// Все сетки труб на карте
public class PipesFadingView {
    private readonly WallsView _walls;
    private readonly HashSet<FadingPipes> _pipes = new();

    public PipesFadingView(WallsView walls) {
        _walls = walls;
    }

    public void FindPipes() {
        _pipes.RemoveWhere(p => p == null);
        _pipes.UnionWith(Object.FindObjectsByType<FadingPipes>(FindObjectsInactive.Exclude, FindObjectsSortMode.None));
    }

    public void UpdateTransparency(IReadOnlyCollection<Vector2Int> settlers) {
        foreach (FadingPipes pipes in _pipes) {
            pipes.UpdateTransparency(_walls, settlers);
        }
    }

    public void Animate() {
        foreach (FadingPipes pipes in _pipes) {
            pipes.Animate();
        }
    }
}
