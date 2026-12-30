using System.Collections.Generic;
using System.Linq;
using LevelGeneration;
using UnityEngine;

namespace Survival {
    // Дороги толпы и привычные места одиночек
    public class CrowdRoads {
        private const int EdgeWidth = 4, Tries = 12, PlaceSearch = 6, EndVariety = 12;
        private const float NearShare = 0.3f, OtherSide = 90f;

        // Проходит мимо жилья, а не сквозь него
        private const float PassDistance = 14f;

        private readonly DistrictPlan _plan;
        private readonly GiantMap _map;

        public CrowdRoads(DistrictPlan plan, GiantMap map) {
            _plan = plan;
            _map = map;
        }

        // Входит с ближнего края карты, проходит улицей возле поселения и уходит через другой
        public List<Vector2Int> Pick(Vector2 settlement) {
            List<Vector2Int> edge = _plan.RoadCells.Where(c => IsNearEdge(c) && _map.IsOutdoors(c)).OrderBy(c => Vector2.Distance(c, settlement)).ToList();
            List<Vector2Int> near = _plan.RoadCells.Where(c => _map.IsOutdoors(c)).OrderBy(c => Mathf.Abs(Vector2.Distance(c, settlement) - PassDistance)).Take(20).ToList();
            if (edge.Count == 0 || near.Count == 0) {
                return null;
            }

            for (int i = 0; i < Tries; i++) {
                Vector2Int start = edge[Random.Range(0, Mathf.CeilToInt(edge.Count * NearShare))];
                Vector2Int middle = near[Random.Range(0, near.Count)];
                Vector2Int end = edge.Where(c => Vector2Int.Distance(c, start) > OtherSide).Skip(Random.Range(0, EndVariety)).DefaultIfEmpty(edge[^1]).First();
                List<Vector2Int> before = _map.FindPath(start, middle, null, false), after = before == null ? null : _map.FindPath(middle, end, null, false);
                if (after != null) {
                    return before.Concat(after.Skip(1)).ToList();
                }
            }

            return null;
        }

        private bool IsNearEdge(Vector2Int cell) {
            RectInt area = _plan.Area;
            return area.Contains(cell) && (cell.x < area.xMin + EdgeWidth || cell.x >= area.xMax - EdgeWidth || cell.y < area.yMin + EdgeWidth || cell.y >= area.yMax - EdgeWidth);
        }

        public List<Vector2Int> FindHabitPlaces() {
            IEnumerable<Vector2> places = _plan.Pavilions.Select(p => p.Footprint.center).Concat(_plan.Playgrounds.Select(p => p.center))
                .Concat(_plan.Houses.Where(h => h != _plan.StartHouse).SelectMany(h => h.Plan.Passages.Where(p => p.IsEntrance).Select(p => h.Position + p.Area.center + Vector2.down * 3f)));
            return places.Select(p => FindFree(Vector2Int.RoundToInt(p))).Where(c => c != null).Select(c => c.Value).Distinct().ToList();
        }

        private Vector2Int? FindFree(Vector2Int cell) {
            for (int down = 0; down <= PlaceSearch; down++) {
                foreach (int side in new[] { 0, -down, down }) {
                    Vector2Int place = cell + new Vector2Int(side, -down);
                    if (_map.IsOutdoors(place) && !_map.IsTight(place)) {
                        return place;
                    }
                }
            }

            return null;
        }
    }
}
