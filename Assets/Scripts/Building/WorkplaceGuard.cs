using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Чертёж не должен закрыть место, где кто-то работает: стол с заставленным стулом молча простаивал бы до конца партии
public class WorkplaceGuard {
    private readonly IGridService _grid;
    private readonly HashSet<Vector2Int> _busy = new();
    private readonly PassageGuard _passages;

    public WorkplaceGuard(IGridService grid, IEnumerable<BuildingBlueprint> blueprints) {
        _grid = grid;
        List<GridObject> furniture = new();
        foreach (GridObject obstacle in grid.Obstacles.Distinct()) {
            if (obstacle != null && !obstacle.BlocksView) {
                _busy.UnionWith(GetCells(obstacle.gameObject, obstacle.transform.position).Select(p => p.cell));
                if (obstacle.TryGetComponent(out Storage _) || obstacle.TryGetComponent(out Survival.Appliance _) || obstacle.TryGetComponent(out Survival.WaterTank _)) {
                    furniture.Add(obstacle);
                }
            }
        }

        foreach (BuildingBlueprint blueprint in blueprints) {
            if (blueprint != null && blueprint.IsPlaced) {
                _busy.UnionWith(blueprint.WorkplaceCells);
                furniture.Add(blueprint.GetComponent<GridObject>());
            }
        }

        _passages = new PassageGuard(_busy, furniture);
    }

    // Рабочие клетки постройки, стоящей в position. Префабу позицию тоже можно задать любую
    public static IEnumerable<(Vector2Int cell, RaceFlags races)> GetCells(GameObject building, Vector3 position) {
        foreach (IWorkplace workplace in building.GetComponents<IWorkplace>()) {
            foreach ((Transform point, RaceFlags races) in workplace.GetWorkplaces()) {
                if (point != null) {
                    yield return (Vector2Int.RoundToInt(point.position - building.transform.position + position), races);
                }
            }
        }
    }

    public bool Allows(GridObject blueprint, IReadOnlyCollection<(Vector2Int cell, RaceFlags races)> own) {
        List<Vector2Int> body = blueprint.GetObjectPositions().Select(p => Vector2Int.RoundToInt(p)).ToList();
        return !body.Any(_busy.Contains) && IsWorkable(RaceFlags.Plants, body, own) && IsWorkable(RaceFlags.Robots, body, own);
    }

    public bool KeepsPassages(GridObject blueprint) => _passages.Allows(blueprint);

    private bool IsWorkable(RaceFlags race, List<Vector2Int> body, IReadOnlyCollection<(Vector2Int cell, RaceFlags races)> own) {
        List<Vector2Int> cells = own.Where(p => (p.races & race) != 0).Select(p => p.cell).ToList();
        return cells.Count == 0 || cells.Any(c => body.Contains(c) || !_grid.IsOccupiedPos(new Vector3(c.x, c.y)) && !_grid.IsPlannedPos(new Vector3(c.x, c.y)));
    }
}
