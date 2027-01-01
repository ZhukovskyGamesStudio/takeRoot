using System.Collections.Generic;
using LevelGeneration;
using UnityEngine;

namespace Survival {
    // Где на улице под ногами не земля: дороги, дорожки, стоянки, площадки
    public class PavedGround {
        private readonly HashSet<Vector2Int> _paved = new();

        // plan == null на нарисованной карте
        public PavedGround(DistrictPlan plan) {
            if (plan == null) {
                return;
            }

            _paved.UnionWith(plan.RoadCells);
            _paved.UnionWith(plan.Paths);
            _paved.UnionWith(plan.ApronCells);
            foreach (RectInt area in plan.Lots) {
                _paved.UnionWith(area.GetCells());
            }

            foreach (RectInt area in plan.Surfaces) {
                _paved.UnionWith(area.GetCells());
            }
        }

        public bool Contains(Vector2Int cell) => _paved.Contains(cell);
    }
}
