using System.Collections.Generic;
using System.Linq;
using LevelGeneration;
using UnityEngine;

namespace Survival {
    // Земля под лапами: на крыльцо медведь не лезет, а след остаётся, только если лёг целиком на одно и то же
    public class BearGround {
        private enum Surface {
            Grass,
            Path,
            Road,
            Paved
        }

        // Крыльцо со ступенью: начинается левее двери и тянется на столько вниз. Лапы медведя в двух клетках от его середины
        private const int PorchWidth = 4, PorchDepth = 3, HalfBear = 2, Narrow = 4;
        private const float TrackReach = 0.7f;

        private readonly DistrictPlan _plan;
        private readonly GiantMap _map;
        private readonly HashSet<Vector2Int> _porches = new(), _fences = new(), _paved;

        // Куда не ступает
        public HashSet<Vector2Int> Avoided { get; } = new();

        public BearGround(DistrictPlan plan, GiantMap map, PlacedHouse den) {
            _plan = plan;
            _map = map;
            _paved = plan.Surfaces.Concat(plan.Lots).SelectMany(s => s.GetCells()).ToHashSet();
            foreach (PlacedHouse house in plan.Houses.Where(h => !h.Plan.IsSupermarket && !h.Plan.IsUtility)) {
                foreach (PassagePlan entrance in house.Plan.Passages.Where(p => p.IsEntrance && !house.Plan.IsWorkshopEntrance(p))) {
                    AddPorch(house, entrance, house != den && !entrance.IsToShop && !house.Plan.IsPublic);
                }
            }

            // Карта препятствий знает у забора только первую клетку. В калитку зверь не пролезет
            _fences.UnionWith(plan.Fences.SelectMany(f => f.Area.GetCells()));
            _fences.UnionWith(plan.Gates.Where(g => !g.IsOpen || g.Area.width < Narrow).SelectMany(g => g.Area.GetCells()));
            Avoided.UnionWith(_fences);
        }

        public bool IsFenced(Vector2Int from, Vector2Int to) => !LineOfViewAlgorithm.CanSee(from, to, _fences);

        private void AddPorch(PlacedHouse house, PassagePlan entrance, bool isAvoided) {
            Vector2Int door = entrance.Area.position + house.Position;
            bool isFacingUs = !house.IsStreetOnNorth;
            RectInt porch = new(door.x - 1, isFacingUs ? door.y - PorchDepth : door.y + 1, PorchWidth, PorchDepth);
            _porches.UnionWith(porch.GetCells());
            if (isAvoided) {
                Avoided.UnionWith(new RectInt(porch.xMin - HalfBear, porch.yMin, porch.width + HalfBear * 2, porch.height).GetCells());
            }
        }

        public bool CanLeaveTrack(Vector2 place) {
            Surface under = GetSurface(Vector2Int.RoundToInt(place));
            for (int x = -1; x <= 1; x++) {
                for (int y = -1; y <= 1; y++) {
                    Vector2Int cell = Vector2Int.RoundToInt(place + new Vector2(x, y) * TrackReach);
                    if (!_map.IsOutdoors(cell) || _porches.Contains(cell) || _fences.Contains(cell) || GetSurface(cell) != under) {
                        return false;
                    }
                }
            }

            return true;
        }

        private Surface GetSurface(Vector2Int cell) {
            return _plan.RoadCells.Contains(cell) ? Surface.Road : _paved.Contains(cell) ? Surface.Paved : _plan.Paths.Contains(cell) ? Surface.Path : Surface.Grass;
        }
    }
}
