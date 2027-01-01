using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Где на кухне фартук: на стене за плитой и столом с мойкой, от края до края гарнитура
    public static class ApronPlanner {
        // y — ряд стены. Гарнитур у ближней к нам стены её не закрывает и не показывает, там фартука нет
        public static IEnumerable<RectInt> GetRuns(HousePlan plan, RoomPlan room) {
            RectInt? run = null;
            IEnumerable<RectInt> places = plan.Furniture.Where(f => f.Type is FurnitureType.Kitchen or FurnitureType.KitchenStove)
                .Select(f => f.Footprint)
                .Where(f => room.Cells.Contains(f.position) && Enumerable.Range(f.xMin, f.width).All(x => plan.Walls.Contains(new Vector2Int(x, f.yMax))))
                .Select(f => new RectInt(f.xMin, f.yMax, f.width, 1))
                .OrderBy(f => f.y).ThenBy(f => f.x);
            foreach (RectInt place in places) {
                if (run is { } last && last.y == place.y && last.xMax == place.xMin) {
                    run = new RectInt(last.x, last.y, last.width + place.width, 1);
                    continue;
                }

                if (run != null) {
                    yield return run.Value;
                }

                run = place;
            }

            if (run != null) {
                yield return run.Value;
            }
        }
    }
}
