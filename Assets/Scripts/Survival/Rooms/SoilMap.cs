using System.Collections.Generic;
using LevelGeneration;
using UnityEngine;

namespace Survival {
    // Где под ногами настоящая земля: газоны и сады, а внутри домов — грядки и клумбы-постели
    public class SoilMap {
        private const float PlotReach = 1.5f;

        private readonly IRoomService _rooms;
        private readonly HashSet<Vector2Int> _paved = new();

        public SoilMap(DistrictPlan plan, IRoomService rooms) {
            _rooms = rooms;
            if (plan == null) {
                return;
            }

            _paved.UnionWith(plan.RoadCells);
            _paved.UnionWith(plan.Paths);
            foreach (RectInt area in plan.Lots) {
                _paved.UnionWith(area.GetCells());
            }

            foreach (RectInt area in plan.Surfaces) {
                _paved.UnionWith(area.GetCells());
            }
        }

        public bool IsSoil(Vector2Int cell) {
            return _rooms.Get(cell).IsOutdoors ? !_paved.Contains(cell) : IsNear(ActiveObjects<FarmingPlot>.All, cell) || IsNear(ActiveObjects<Bed>.All, cell);
        }

        private static bool IsNear<T>(IReadOnlyList<T> objects, Vector2Int cell) where T : Component {
            for (int i = 0; i < objects.Count; i++) {
                if (objects[i] is Bed bed && bed.Race != Race.Plants) {
                    continue;
                }

                if (((Vector2)objects[i].transform.position - cell).sqrMagnitude <= PlotReach * PlotReach) {
                    return true;
                }
            }

            return false;
        }
    }
}
