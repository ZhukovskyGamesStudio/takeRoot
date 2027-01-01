using System.Collections.Generic;
using System.Linq;
using LevelGeneration;
using UnityEngine;

namespace Survival {
    // Земля под лапами: на крыльцо большой зверь не лезет, а след остаётся, только если лёг целиком на одно и то же
    public class CreatureGround {
        private enum Surface {
            Grass,
            Path,
            Road,
            Paved
        }

        // Крыльцо со ступенью: начинается левее двери и тянется на столько вниз. Лапы большого зверя в двух клетках от его середины
        private const int PorchWidth = 4, PorchDepth = 3, HalfBody = 2, Narrow = 4;
        private const float TrackReach = 0.7f;

        private readonly DistrictPlan _plan;
        private readonly GiantMap _map;
        private readonly HashSet<Vector2Int> _porches = new(), _fences = new(), _paved = new();

        // plan == null на нарисованной карте: там ничего не огорожено
        public CreatureGround(DistrictPlan plan, GiantMap map) {
            _plan = plan;
            _map = map;
            if (plan == null) {
                return;
            }

            _paved.UnionWith(plan.Surfaces.Concat(plan.Lots).SelectMany(s => s.GetCells()).Concat(plan.ApronCells));
            _porches.UnionWith(FindPorches(_ => true).SelectMany(p => p.GetCells()));

            // Через забор не бьёт и следов на нём не оставляет. В калитку большой зверь не пролезет
            _fences.UnionWith(plan.Fences.SelectMany(f => f.Area.GetCells()));
            _fences.UnionWith(plan.Gates.Where(g => !g.IsOpen || g.Area.width < Narrow).SelectMany(g => g.Area.GetCells()));
        }

        // Куда не ступает большой зверь. К своему дому подходит вплотную
        public HashSet<Vector2Int> GetAvoided(PlacedHouse home) {
            HashSet<Vector2Int> avoided = new(_fences);
            if (_plan != null) {
                foreach (RectInt porch in FindPorches(h => h != home && !h.Plan.IsPublic, true)) {
                    avoided.UnionWith(new RectInt(porch.xMin - HalfBody, porch.yMin, porch.width + HalfBody * 2, porch.height).GetCells());
                }
            }

            return avoided;
        }

        public bool IsFenced(Vector2Int from, Vector2Int to) => !LineOfViewAlgorithm.CanSee(from, to, _fences);

        private IEnumerable<RectInt> FindPorches(System.Func<PlacedHouse, bool> isSuitable, bool isHomesOnly = false) {
            foreach (PlacedHouse house in _plan.Houses.Where(h => !h.Plan.IsSupermarket && !h.Plan.IsUtility && isSuitable(h))) {
                foreach (PassagePlan entrance in house.Plan.Passages.Where(p => p.IsEntrance && !house.Plan.IsWorkshopEntrance(p) && !(isHomesOnly && p.IsToShop))) {
                    Vector2Int door = entrance.Area.position + house.Position;
                    yield return new RectInt(door.x - 1, house.IsStreetOnNorth ? door.y + 1 : door.y - PorchDepth, PorchWidth, PorchDepth);
                }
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
            return _plan == null ? Surface.Grass : _plan.RoadCells.Contains(cell) ? Surface.Road : _paved.Contains(cell) ? Surface.Paved : _plan.Paths.Contains(cell) ? Surface.Path : Surface.Grass;
        }
    }
}
