using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Дверь непрозрачная, пока клетки за ней не открыты, и просвечивает, когда за неё уже заглянули
public class DoorsView {
    private class Door {
        public GridObject Object;
        public Vector2Int[] Cells;
        public FadingRenderers Renderers;
    }

    private readonly WallsView _walls;
    private readonly Dictionary<GridObject, Door> _doors = new();

    public DoorsView(WallsView walls) {
        _walls = walls;
    }

    // Дверь среди преград узнаём по спрайту выше клетки, которую она закрывает
    public void SetObstacles(IEnumerable<GridObject> viewBlockers) {
        HashSet<GridObject> current = new(viewBlockers.Where(o => o.SizeY > 1));
        foreach (GridObject removed in _doors.Keys.Where(d => !current.Contains(d)).ToList()) {
            _doors.Remove(removed);
        }

        foreach (GridObject door in current.Where(d => !_doors.ContainsKey(d))) {
            _doors[door] = new Door {
                Object = door,
                Cells = Enumerable.Range(0, door.SizeX).Select(x => new Vector2Int(door.X + x, door.Y)).ToArray(),
                Renderers = new FadingRenderers(door.GetComponentsInChildren<SpriteRenderer>(true)
                    .Where(r => r.GetComponentInParent<IMarkOverObject>(true) == null))
            };
        }
    }

    // Издали дома закрыты крышами вместе с дверями. У подвала крыши нет
    public void UpdateTransparency(CellMask openedCells, OpaqueCells opaqueCells, bool isFar) {
        foreach (Door door in _doors.Values) {
            bool isUnderRoof = isFar && !Storeys.IsUnderground(door.Object.Y);
            door.Renderers.IsTransparent = !isUnderRoof && !door.Object.IsEdgeOn && GetCellsBehind(door.Object).Any(c => openedCells.Contains(c) && !opaqueCells.Contains(c));
            door.Renderers.SetVisible(door.Object.IsEdgeOn || !_walls.IsDoorCovered(door.Cells));
        }

        foreach (EdgeDoorView door in ActiveObjects<EdgeDoorView>.All) {
            door.UpdateHeight(_walls);
        }
    }

    // Клетки, поверх которых нарисованы непрозрачные двери: туман на них закрывал бы саму дверь
    public IEnumerable<Vector2Int> CellsCoveredByDoors(CellMask seenCells) {
        foreach (Door door in _doors.Values) {
            if (door.Renderers.IsTransparent) {
                continue;
            }

            foreach (Vector2Int cell in GetCellsBehind(door.Object)) {
                if (seenCells.Contains(cell.x, door.Object.Y)) {
                    yield return cell;
                }
            }
        }
    }

    public void Animate() {
        foreach (Door door in _doors.Values) {
            door.Renderers.Animate();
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
