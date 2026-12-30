using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Трубы одной сетки. Просвечивают вместе со срезанной стеной, а перед поселенцем только рядом с ним:
// сетка тянется на полкомнаты, и целиком она погасла бы там, где никто никому не мешает
public class FadingPipes : MonoBehaviour {
    private const float FadeTime = 0.4f;

    // Середина поселенца над его клеткой, до какого расстояния от неё трубы прозрачные и откуда снова целые
    private const float BodyHeight = 0.6f, ClearRadius = 1f, FullRadius = 2.1f;

    private Mesh _mesh;
    private Vector2[] _points;
    private float[] _targets, _alphas;
    private Color[] _colors;
    private Rect _reach;
    private float _depth;
    private Vector2Int _wall;
    private int _wallWidth;
    private bool _isHiddenWithWall, _isChanging;
    private int _state = 1f.GetHashCode();

    // Точки сетки и глубина на карте. wallWidth — сколько клеток стены за трубами, 0 — стены нет
    public void Init(Mesh mesh, Vector2 position, float depth, Vector2Int wall, int wallWidth, bool isHiddenWithWall) {
        _mesh = mesh;
        _points = mesh.vertices.Select(v => (Vector2)v + position).ToArray();
        _targets = Enumerable.Repeat(1f, _points.Length).ToArray();
        _alphas = _targets.ToArray();
        _colors = mesh.colors;
        Vector2 min = _points.Aggregate(Vector2.Min) - Vector2.one * FullRadius, max = _points.Aggregate(Vector2.Max) + Vector2.one * FullRadius;
        _reach = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        _depth = depth;
        _wall = wall;
        _wallWidth = wallWidth;
        _isHiddenWithWall = isHiddenWithWall;
    }

    public void UpdateTransparency(WallsView walls, IReadOnlyCollection<Vector2Int> settlers) {
        bool isWallCut = IsWallCut(walls);
        float whole = !isWallCut ? 1f : _isHiddenWithWall ? 0f : FadingRenderers.GhostAlpha;
        // Сеток сотни, а поселенцы почти всегда далеко от них: список и точки считаются, только если что-то сменилось
        int state = settlers.Where(IsBehind).Aggregate(whole.GetHashCode(), (hash, s) => hash * 397 ^ s.GetHashCode());
        if (state == _state) {
            return;
        }

        _state = state;
        List<Vector2> bodies = settlers.Where(IsBehind).Select(GetBody).ToList();
        _isChanging = true;
        for (int i = 0; i < _points.Length; i++) {
            float distance = bodies.Count == 0 ? FullRadius : bodies.Min(b => Vector2.Distance(b, _points[i]));
            _targets[i] = Mathf.Min(whole, Mathf.Lerp(FadingRenderers.GhostAlpha, 1f, Mathf.InverseLerp(ClearRadius, FullRadius, distance)));
        }
    }

    private bool IsWallCut(WallsView walls) {
        for (int x = 0; x < _wallWidth; x++) {
            if (!walls.IsFull(_wall + Vector2Int.right * x)) {
                return true;
            }
        }

        // Кусок шириной в клетку бывает как раз у перегородки, а стена там всегда целая: смотрим на соседей
        return _wallWidth == 1 && (walls.IsCut(_wall + Vector2Int.left) || walls.IsCut(_wall + Vector2Int.right));
    }

    // Стоящих ближе к зрителю трубы не закрывают
    private bool IsBehind(Vector2Int settler) => settler.y > _depth && _reach.Contains(GetBody(settler));

    private static Vector2 GetBody(Vector2Int settler) => settler + Vector2.up * BodyHeight;

    public void Animate() {
        if (!_isChanging) {
            return;
        }

        _isChanging = false;
        bool isMoved = false;
        float step = Time.unscaledDeltaTime / FadeTime;
        for (int i = 0; i < _alphas.Length; i++) {
            if (Mathf.Approximately(_alphas[i], _targets[i])) {
                continue;
            }

            _alphas[i] = Mathf.MoveTowards(_alphas[i], _targets[i], step);
            _colors[i].a = _alphas[i];
            isMoved = true;
        }

        if (isMoved) {
            _isChanging = true;
            _mesh.colors = _colors;
        }
    }
}
