using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // В частном секторе тротуар один: узкая асфальтовая дорожка за обочиной, с одной и той же стороны по всей улице.
    // Ложится до участков: заборы встают уже за ней
    public class RuralWalkPlanner {
        // Короткий кусок у перекрёстка продолжает тротуар улицы
        private const float Aside = 1.5f, HalfWidth = 1.1f, Shortest = 6f, ToRoad = 1f;

        private readonly DistrictPlan _plan;

        public RuralWalkPlanner(DistrictPlan plan) => _plan = plan;

        public void PlanAll() {
            List<Vector2Int> taken = new();
            foreach (RoadLine road in _plan.Roads.Where(r => r.IsRough && r.IsStreet).ToList()) {
                foreach (List<Vector2> run in FindRuns(road, road.WalkSide)) {
                    _plan.AddTrail(run, HalfWidth, true);
                    _plan.Trails[^1].IsAtKerb = true;
                    taken.AddRange(_plan.Trails[^1].GetCells().Where(_plan.Area.Contains));
                }
            }

            _plan.RoadCells.UnionWith(taken);
        }

        private List<List<Vector2>> FindRuns(RoadLine road, int side) {
            List<List<Vector2>> runs = new();
            List<Vector2> run = new();
            CityWalk walk = new(road.Points);
            for (float along = 0f; along <= walk.Length; along++) {
                (Vector2 point, Vector2 direction) = walk.GetPoint(along);
                Vector2 place = point + Vector2.Perpendicular(direction) * (side * (road.Reach + Aside));
                if (_plan.Owns(Vector2Int.RoundToInt(place)) && IsClear(road, place)) {
                    run.Add(place);
                    continue;
                }

                Finish();
            }

            Finish();
            return runs;

            void Finish() {
                if (run.Count >= Shortest) {
                    runs.Add(run);
                }

                run = new List<Vector2>();
            }
        }

        private bool IsClear(RoadLine road, Vector2 place) {
            const int toHouse = 5;
            RectInt cells = new(Vector2Int.RoundToInt(place) - Vector2Int.one, Vector2Int.one * 3);
            return !_plan.Roads.Any(r => r != road && r.IsPaved && CityCurve.IsNear(r.Points, place, r.Width / 2f + ToRoad)) && cells.GetCells().All(c => !_plan.Area.Contains(c) || _plan.IsWalkable(c)) &&
                   !_plan.Houses.Any(h => new RectInt(h.Area.xMin - toHouse, h.Area.yMin - toHouse, h.Area.width + 2 * toHouse, h.Drawn.height + 2 * toHouse).Overlaps(cells));
        }
    }
}
