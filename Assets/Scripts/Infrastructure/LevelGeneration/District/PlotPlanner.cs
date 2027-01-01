using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Делит землю между домами: участки растут от домов во все стороны, пока не упрутся в улицу, соседа или предел
    public class PlotPlanner {
        // Метров десять в стороны и тридцать в глубину, как на настоящих шести сотках
        private const int MaxSide = 14, MaxBack = 46, MaxFront = 24;

        // Метр обочины вдоль края клетки: улица бывает уже за ним, и к калитке подходят отсюда
        private const int Verge = 2;
        private static readonly Side[] Sides = { Side.South, Side.North, Side.West, Side.East };

        private readonly DistrictPlan _plan;
        private readonly RectInt _land;
        private readonly HashSet<Vector2Int> _taken = new();

        public PlotPlanner(DistrictPlan plan) {
            _plan = plan;
            _land = new RectInt(plan.Area.position + Vector2Int.one * Verge, plan.Area.size - Vector2Int.one * (2 * Verge));
        }

        public void Divide() {
            foreach (PlacedHouse house in _plan.Houses) {
                house.Plot = house.Plan.IsPublic ? house.Grounds : house.Area;
                _taken.UnionWith(house.Plot.GetCells());
            }

            _taken.UnionWith(_plan.ApronCells);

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

            foreach (PlacedHouse house in growing) {
                CloseGap(house, Side.South);
                CloseGap(house, Side.North);
                CloseGap(house, Side.West);
                CloseGap(house, Side.East);
            }
        }

        // Ничья полоса между двумя участками узка для прохода: её забирает сосед, и забор между ними один
        private void CloseGap(PlacedHouse house, Side side) {
            const int maxGap = 11;
            RectInt plot = house.Plot;
            for (int depth = 0; depth <= maxGap; depth++) {
                RectInt strip = GetStrip(plot, side);
                bool isBlocked = strip.GetCells().Any(c => !_land.Contains(c) || _plan.RoadCells.Contains(c) || _taken.Contains(c));
                if (!isBlocked) {
                    plot.SetMinMax(Vector2Int.Min(plot.min, strip.min), Vector2Int.Max(plot.max, strip.max));
                    continue;
                }

                if (depth > 0 && _plan.Houses.Any(h => h != house && h.Plan.IsPrivate && h.Plot.Overlaps(strip))) {
                    house.Plot = plot;
                    _taken.UnionWith(plot.GetCells());
                }

                return;
            }
        }

        private bool TryGrow(PlacedHouse house, Side side) {
            RectInt plot = house.Plot, strip = GetStrip(plot, side);
            if (GetDistance(house, side) >= GetLimit(house, side) || strip.GetCells().Any(c => !_land.Contains(c) || _plan.RoadCells.Contains(c) || _taken.Contains(c))) {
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
