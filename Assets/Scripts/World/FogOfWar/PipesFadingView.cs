using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Все сетки труб на карте
public class PipesFadingView {
    private readonly WallsView _walls;
    // Трубы проложены вместе с домами, поэтому ищем их один раз
    private readonly FadingPipes[] _pipes = Object.FindObjectsByType<FadingPipes>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);

    public PipesFadingView(WallsView walls) {
        _walls = walls;
    }

    public IEnumerator UpdateTransparency(IReadOnlyCollection<Vector2Int> settlers) {
        foreach (FadingPipes pipes in _pipes) {
            pipes.UpdateTransparency(_walls, settlers);
            yield return null;
        }
    }

    public void Animate() {
        foreach (FadingPipes pipes in _pipes) {
            pipes.Animate();
        }
    }
}
