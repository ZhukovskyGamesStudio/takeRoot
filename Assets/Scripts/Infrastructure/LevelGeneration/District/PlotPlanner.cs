using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Делит землю между домами: участки растут от домов во все стороны, пока не упрутся в улицу, соседа или предел
    public class PlotPlanner {
        // Метров десять в стороны и тридцать в глубину, как на настоящих шести сотках
        private const int MaxSide = 14, MaxBack = 46, MaxFront = 24;
        private static readonly Side[] Sides = { Side.South, Side.North, Side.West, Side.East };

        private readonly DistrictPlan _plan;
        private readonly HashSet<Vector2Int> _taken = new();

        public PlotPlanner(DistrictPlan plan) {
            _plan = plan;
        }

        public void Divide() {
            foreach (PlacedHouse house in _plan.Houses) {
                house.Plot = house.Plan.IsPublic ? house.Grounds : house.Area;
                _taken.UnionWith(house.Plot.GetCells());
            }

            // Двор многоэтажки и земля у гаражей ничьи
            List<PlacedHouse> growing = _plan.Houses.Where(h => h.Plan.IsPrivate).ToList();
            bool isGrowing = true;
            while (isGrowing) {
                isGrowing = false;
                foreach (PlacedHouse house in growing) {
                    foreach (Side side in Sides) {
                        isGrowing |= TryGrow(house, side);
                    }
                }
            }
        }

        private bool TryGrow(PlacedHouse house, Side side) {
            RectInt plot = house.Plot, strip = GetStrip(plot, side);
            if (GetDistance(house, side) >= GetLimit(house, side) || strip.GetCells().Any(c => !_plan.Area.Contains(c) || _plan.RoadCells.Contains(c) || _taken.Contains(c))) {
                return false;
            }

            _taken.UnionWith(strip.GetCells());
            plot.min = Vector2Int.Min(plot.min, strip.min);
            plot.max = Vector2Int.Max(plot.max, strip.max);
            house.Plot = plot;
            return true;
        }

        private static RectInt GetStrip(RectInt plot, Side side) => side switch {
            Side.South => new RectInt(plot.xMin, plot.yMin - 1, plot.width, 1),
            Side.North => new RectInt(plot.xMin, plot.yMax, plot.width, 1),
            Side.West => new RectInt(plot.xMin - 1, plot.yMin, 1, plot.height),
            _ => new RectInt(plot.xMax, plot.yMin, 1, plot.height)
        };

        private static int GetDistance(PlacedHouse house, Side side) => side switch {
            Side.South => house.Area.yMin - house.Plot.yMin,
            Side.North => house.Plot.yMax - house.Area.yMax,
            Side.West => house.Area.xMin - house.Plot.xMin,
            _ => house.Plot.xMax - house.Area.xMax
        };

        private static int GetLimit(PlacedHouse house, Side side) {
            if (side == house.Street) {
                return MaxFront;
            }

            return side == GetOpposite(house.Street) ? MaxBack : MaxSide;
        }

        private static Side GetOpposite(Side side) => side switch { Side.South => Side.North, Side.North => Side.South, Side.West => Side.East, _ => Side.West };
    }
}
