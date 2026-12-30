using System.Collections.Generic;
using UnityEngine;

namespace Survival {
    public class ThreatService : IThreatService {
        private readonly List<IThreat> _threats = new();
        private readonly GiantMap _map;

        public IReadOnlyList<IThreat> Threats => _threats;

        public ThreatService(GiantMap map) {
            _map = map;
        }

        public void Add(IThreat threat) {
            _threats.Add(threat);
        }

        public void Remove(IThreat threat) {
            _threats.Remove(threat);
        }

        // Великаны не поднимаются по лестницам, поэтому на других этажах их не боятся
        public IThreat GetThreat(AI.Settler settler) {
            Vector2Int cell = settler.PosOnGrid;
            if (_threats.Count == 0 || Storeys.GetStorey(cell.y) != 0) {
                return null;
            }

            IThreat nearest = null;
            float nearestDistance = float.MaxValue;
            foreach (IThreat threat in _threats) {
                float distance = Vector2Int.Distance(threat.Cell, cell);
                bool isScary = threat.Prey == settler || distance < threat.FearRadius && _map.CanSee(threat.Cell, cell);
                if (isScary && distance < nearestDistance) {
                    nearest = threat;
                    nearestDistance = distance;
                }
            }

            return nearest;
        }
    }
}
