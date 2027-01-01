using System.Collections.Generic;
using LevelGeneration;
using UnityEngine;

namespace Survival {
    // Где под ногами настоящая земля: газоны и сады, а внутри домов — грядки и клумбы-постели
    public class SoilMap {
        private const float PlotReach = 1.5f;

        private readonly IRoomService _rooms;
        private readonly PavedGround _paved;

        public SoilMap(DistrictPlan plan, IRoomService rooms) {
            _rooms = rooms;
            _paved = new PavedGround(plan);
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
