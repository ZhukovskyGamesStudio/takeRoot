using System.Collections.Generic;
using System.Linq;
using Settlers.Test;
using UnityEngine;

// Дверь непрозрачная, пока клетки за ней не открыты, и просвечивает, когда за неё уже заглянули
public class DoorsView {
    private const float TransparentAlpha = 0.4f;
    private const float FadeTime = 0.4f;

    private class Door {
        public GridObject Object;
        public SpriteRenderer[] Renderers;
        public bool IsTransparent;
        public float Alpha = 1f;
    }

    private readonly Dictionary<GridObject, Door> _doors = new();

    // Дверь среди преград узнаём по спрайту выше клетки, которую она закрывает
    public void SetObstacles(IEnumerable<GridObject> obstacles) {
        HashSet<GridObject> current = new(obstacles.Where(o => o.BlocksView && o.SizeY > 1));
        foreach (GridObject removed in _doors.Keys.Where(d => !current.Contains(d)).ToList()) {
            _doors.Remove(removed);
        }

        foreach (GridObject door in current.Where(d => !_doors.ContainsKey(d))) {
            _doors[door] = new Door {
                Object = door,
                Renderers = door.GetComponentsInChildren<SpriteRenderer>(true)
                    .Where(r => r.GetComponentInParent<PlannedJobView>(true) == null)
                    .ToArray()
            };
        }
    }

    public void UpdateTransparency(HashSet<Vector2Int> openedCells, HashSet<Vector2Int> blockingViews) {
        foreach (Door door in _doors.Values) {
            door.IsTransparent = GetCellsBehind(door.Object).Any(c => openedCells.Contains(c) && !blockingViews.Contains(c));
        }
    }

    // Клетки, поверх которых нарисованы непрозрачные двери: туман на них закрывал бы саму дверь
    public IEnumerable<Vector2Int> CellsCoveredByDoors(HashSet<Vector2Int> seenCells) {
        foreach (Door door in _doors.Values) {
            if (door.IsTransparent) {
                continue;
            }

            foreach (Vector2Int cell in GetCellsBehind(door.Object)) {
                if (seenCells.Contains(new Vector2Int(cell.x, door.Object.Y))) {
                    yield return cell;
                }
            }
        }
    }

    public void Animate() {
        foreach (Door door in _doors.Values) {
            float target = door.IsTransparent ? TransparentAlpha : 1f;
            if (Mathf.Approximately(door.Alpha, target)) {
                continue;
            }

            door.Alpha = Mathf.MoveTowards(door.Alpha, target, Time.unscaledDeltaTime / FadeTime);
            foreach (SpriteRenderer renderer in door.Renderers) {
                if (renderer == null) {
                    continue;
                }

                Color color = renderer.color;
                color.a = door.Alpha;
                renderer.color = color;
            }
        }
    }

    private static IEnumerable<Vector2Int> GetCellsBehind(GridObject door) {
        for (int x = 0; x < door.SizeX; x++) {
            for (int y = 1; y < door.SizeY; y++) {
                yield return new Vector2Int(door.X + x, door.Y + y);
            }
        }
    }
}
