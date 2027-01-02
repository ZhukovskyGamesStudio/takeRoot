using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Сквер на пустом месте квартала: дорожки крест-накрест и по кругу, лавки с урнами, фонари и цветник посередине. Деревья сажает TreePlanner
    public class GardenPlanner {
        private const int Edge = 7;
        private const float Center = 7f, Ring = TrailLine.Narrow + 0.4f, Alley = TrailLine.Wide;
        private readonly DistrictPlan _plan;

        public GardenPlanner(DistrictPlan plan) {
            _plan = plan;
        }

        // false — место уже чем-то занято
        public bool Plan(RectInt area) {
            if (!_plan.IsFree(area)) {
                return false;
            }

            _plan.Gardens.Add(area);
            RectInt ring = new(area.xMin + Edge, area.yMin + Edge, area.width - 2 * Edge, area.height - 2 * Edge);
            Vector2Int center = Vector2Int.RoundToInt(ring.center);
            Vector2 low = ring.min, high = ring.max;
            AddWay(new List<Vector2> { low, new(low.x, high.y), high, new(high.x, low.y), low }, Ring);
            foreach (Vector2Int way in new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right }) {
                AddWay(new List<Vector2> { center, FindRoad(center, way, way.x == 0 ? ring.height / 2 : ring.width / 2) }, Alley);
            }

            AddCenter(center);
            AddBenches(ring, center);
            return true;
        }

        // Аллея выходит на соседний тротуар, если он рядом, иначе кончается на кольце
        private Vector2 FindRoad(Vector2Int center, Vector2Int way, int toRing) {
            const int maxExit = 44, under = 2;
            Vector2Int side = new(way.y, way.x);
            for (int i = 1; i < maxExit; i++) {
                Vector2Int cell = center + way * (toRing + i);
                if (_plan.RoadCells.Contains(cell)) {
                    return cell + way * under;
                }

                if (!_plan.IsOpen(cell) || !_plan.IsOpen(cell + side) || !_plan.IsOpen(cell - side) || _plan.Houses.Any(h => h.Drawn.Contains(cell) || h.Grounds.Contains(cell))) {
                    break;
                }
            }

            return center + way * toRing;
        }

        // Круглая площадка с цветником
        private void AddCenter(Vector2Int center) {
            const int beds = 3;
            AddWay(new List<Vector2> { center, center + Vector2.right * 0.1f }, Center);
            int width = FurnitureShapes.Get(FurnitureType.FlowerStrip).Width;
            for (int i = 0; i < beds; i++) {
                _plan.AddObject(new FurniturePlan { Type = FurnitureType.FlowerStrip, Position = new Vector2Int(center.x - width * beds / 2 + i * width, center.y) });
            }
        }

        // Лавки нарисованы лицом к нам, поэтому стоят над дорожками
        private void AddBenches(RectInt ring, Vector2Int center) {
            const int above = 3, step = 13, binGap = 2;
            foreach (int y in new[] { ring.yMin, center.y }) {
                for (int x = ring.xMin + step / 2; x + step / 2 < ring.xMax; x += step) {
                    TryAdd(FurnitureType.Bench, x, y + above);
                    TryAdd(FurnitureType.GarbageBin, x + FurnitureShapes.Get(FurnitureType.Bench).Width + binGap, y + above);
                }
            }

            foreach (Vector2Int corner in new[] { ring.min, new Vector2Int(ring.xMax, ring.yMin), new Vector2Int(ring.xMin, ring.yMax), ring.max }) {
                TryAdd(FurnitureType.Lamppost, corner.x + (corner.x < center.x ? above : -above), corner.y + (corner.y < center.y ? above : -above));
            }
        }

        private void TryAdd(FurnitureType type, int x, int y) {
            FurniturePlan item = new() { Type = type, Position = new Vector2Int(x, y) };
            if (_plan.IsFree(item.Footprint)) {
                _plan.AddObject(item);
            }
        }

        private void AddWay(List<Vector2> points, float halfWidth) {
            _plan.AddTrail(points, halfWidth, true);
            _plan.Paths.UnionWith(_plan.Trails[^1].GetCells().Where(c => _plan.Area.Contains(c) && !_plan.RoadCells.Contains(c)));
        }
    }
}
