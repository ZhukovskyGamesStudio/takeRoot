using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Окна и наличники просвечивают, когда стена под ними срезана, а навесная мебель и картины пропадают
public class WallDecorsView {
    private class Decor {
        public WallDecor Source;
        public Vector2Int[] Cells;
        public FadingRenderers Renderers;
    }

    private readonly WallsView _walls;
    private readonly HashSet<WallDecor> _known = new();

    // По рядам стен: пока срез ряда не меняется, и на его стенах всё по-прежнему
    private readonly Dictionary<int, List<Decor>> _rows = new();
    private readonly List<Decor> _apartFromWalls = new(), _new = new();
    private readonly HashSet<Decor> _changing = new();

    public WallDecorsView(WallsView walls) {
        _walls = walls;
        WallDecor.Appeared.Clear();
        WallDecor.Appeared.AddRange(Object.FindObjectsByType<WallDecor>(FindObjectsInactive.Exclude, FindObjectsSortMode.None));
        FindNew();
    }

    // Возвращает, появилось ли что-то новое
    public bool FindNew() {
        if (WallDecor.Appeared.Count == 0) {
            return false;
        }

        // Занавес сняли или картину сорвали
        if (_known.RemoveWhere(d => d == null) > 0) {
            foreach (List<Decor> decors in _rows.Values.Append(_apartFromWalls).Append(_new)) {
                decors.RemoveAll(d => d.Source == null);
            }
        }

        foreach (WallDecor decor in WallDecor.Appeared.Where(d => d != null && !d.IsLow && _known.Add(d))) {
            Decor known = new() {
                Source = decor,
                Cells = decor.GetWallCells().ToArray(),
                Renderers = new FadingRenderers(decor.GetComponentsInChildren<SpriteRenderer>(true).Where(r => r != decor.Glow),
                    decor.IsHiddenWithWall ? 0f : FadingRenderers.GhostAlpha, decor.Line)
            };
            _new.Add(known);
            int row = Vector2Int.RoundToInt(decor.transform.position).y;
            if (decor.CellsBehind != null) {
                _apartFromWalls.Add(known);
            } else if (_rows.TryGetValue(row, out List<Decor> decors)) {
                decors.Add(known);
            } else {
                _rows[row] = new List<Decor> { known };
            }
        }

        WallDecor.Appeared.Clear();
        return true;
    }

    public IEnumerator UpdateTransparency(IReadOnlyCollection<Vector2Int> settlers) {
        foreach (Decor decor in _apartFromWalls) {
            UpdateTransparency(decor, settlers);
        }

        // Наличник закрывает и стена перед ним, а не только своя
        foreach (int row in _walls.ChangedRows.SelectMany(r => Enumerable.Range(r, WallsView.DoorCoveringDistance + 1)).Distinct().ToList()) {
            if (!_rows.TryGetValue(row, out List<Decor> decors)) {
                continue;
            }

            foreach (Decor decor in decors) {
                UpdateTransparency(decor, settlers);
            }

            yield return null;
        }

        foreach (Decor decor in _new) {
            UpdateTransparency(decor, settlers);
        }

        _new.Clear();
    }

    private void UpdateTransparency(Decor decor, IReadOnlyCollection<Vector2Int> settlers) {
        // Занавес снесли, а стены ещё не пересчитаны
        if (decor.Source == null) {
            return;
        }

        bool isTransparent = decor.Source.CellsBehind is { } behind ? settlers.Any(behind.Contains) : decor.Cells.Any(c => !_walls.IsFull(c));
        if (decor.Renderers.IsTransparent != isTransparent) {
            decor.Renderers.IsTransparent = isTransparent;
            _changing.Add(decor);
        }

        if (decor.Source.CellsBehind == null && !decor.Source.IsWindow && !decor.Source.IsHiddenWithWall) {
            decor.Renderers.SetVisible(!_walls.IsDoorCovered(decor.Cells));
        }
    }

    public void Animate() {
        _changing.RemoveWhere(d => !d.Renderers.Animate());
    }
}
