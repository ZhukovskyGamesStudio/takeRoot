using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    // Площадки с мусорными контейнерами
    public class GarbagePlanner {
        private readonly Random _random;
        private readonly DistrictPlan _plan;

        public GarbagePlanner(Random random, DistrictPlan plan) {
            _random = random;
            _plan = plan;
        }

        public void PlanAll() {
            const int aside = 3, below = 7;
            // Навес контейнеров высокий: у гаражей, будок и стоянок он налезал бы на крышу и на машины, поэтому на это время место вокруг них занято
            List<RectInt> besideRoofs = _plan.Houses.Where(h => h.Plan.IsUtility).Select(h => h.Drawn).Concat(_plan.Lots).Select(r => new RectInt(r.xMin - aside, r.yMin - below, r.width + 2 * aside, r.height + below + aside)).ToList();
            int gardens = _plan.Gardens.Count;
            _plan.Gardens.AddRange(besideRoofs);
            AddGarbage();
            _plan.Gardens.RemoveRange(gardens, besideRoofs.Count);
        }

        // Контейнеры за оградой, одни на два-три дома: у дворового проезда, в стороне от окон, перекрёстков и детей. Где пятнадцати метров до дома нет, ближе.
        // Открытая сторона смотрит вниз: над проездом стоят вплотную или сразу за тротуаром, а сбоку перед ними мощёная площадка
        private void AddGarbage() {
            const float toCrossing = 14f, apart = 110f, housesPerSite = 2.5f, step = 3f, maxSlope = 0.2f, atKerb = 1f, behindFootway = 3f;
            const int toPlayground = 30, yard = 4, toRack = 6;
            Vector2Int size = new(FurnitureShapes.Get(FurnitureType.TrashSite).Width, FurnitureShapes.Get(FurnitureType.TrashSite).Depth);
            int left = Mathf.Max(1, Mathf.RoundToInt(_plan.Houses.Count(h => h.Plan.IsApartments) / housesPerSite));
            List<Vector2> sites = new();
            List<RectInt> poles = _plan.Objects.Where(o => o.Type is FurnitureType.PowerPole or FurnitureType.Lamppost or FurnitureType.TallLamp).Select(o => o.Footprint).ToList();
            // Сначала дворовые проезды, к улице баки выносят, только если во дворе места нет
            foreach ((bool isDrive, int toHouse) in new[] { (true, 30), (true, 24), (true, 18), (false, 30), (false, 18), (true, 12), (false, 12), (true, 8), (false, 8) }) {
                // Совсем вплотную только там, где иначе не было бы ни одной площадки
                if (toHouse < 12 && sites.Count > 0) {
                    return;
                }

                List<RectInt> near = _plan.Houses.Where(h => !h.Plan.IsUtility || h.Plan.IsShop).Select(h => Widen(h.Drawn, toHouse)).Concat(_plan.Playgrounds.Select(p => Widen(p, toPlayground))).Concat(_plan.Houses.Select(h => h.Plot)).Concat(_plan.Gardens)
                    .Concat(_plan.Objects.Where(o => o.Type == FurnitureType.CarpetRack).Select(o => Widen(o.Drawn, toRack))).ToList();
                foreach (RoadLine road in _plan.Roads.Where(r => !r.IsTrack && !r.IsPocket && r.IsDrive == isDrive).OrderBy(_ => _random.Next())) {
                    float length = CityCurve.GetLength(road.Points);
                    for (float along = size.x / 2f; along < length - size.x / 2f; along += step) {
                        (Vector2 point, Vector2 direction) = CityCurve.GetPoint(road.Points, along);
                        bool isBeside = Mathf.Abs(direction.x) <= maxSlope;
                        if (!isBeside && Mathf.Abs(direction.y) > maxSlope || _plan.Roads.Any(r => r != road && CityCurve.GetNearest(r.Points, point).distance < r.Reach + toCrossing)) {
                            continue;
                        }

                        foreach ((int side, float gap) in isBeside ? new[] { (1, atKerb), (-1, atKerb), (1, behindFootway), (-1, behindFootway) } : new[] { (0, 0f), (0, behindFootway) }) {
                            int front = isBeside ? yard : 0;
                            Vector2Int cell = side switch {
                                0 => new Vector2Int(Mathf.RoundToInt(point.x - size.x / 2f), Mathf.CeilToInt(point.y + road.Reach + gap)),
                                1 => new Vector2Int(Mathf.CeilToInt(point.x + road.Reach + gap), Mathf.RoundToInt(point.y)),
                                _ => new Vector2Int(Mathf.FloorToInt(point.x - road.Reach - gap) - size.x + 1, Mathf.RoundToInt(point.y))
                            };
                            RectInt place = new(cell.x - 1, cell.y - front, size.x + 2, size.y + 1 + front);
                            bool isOnGrass = !isBeside && gap > 0f && !new RectInt(cell.x, cell.y - 1, size.x, 1).GetCells().All(_plan.Paths.Contains);
                            // Столб не стоит в подъезде к бакам
                            RectInt drive = new() { min = new Vector2Int(Mathf.FloorToInt(Mathf.Min(point.x, cell.x)) - 1, cell.y - front - 1), max = new Vector2Int(Mathf.CeilToInt(Mathf.Max(point.x, cell.x + size.x)) + 1, cell.y + 1) };
                            bool isAtPole = isBeside && poles.Any(drive.Overlaps);
                            if (isOnGrass || isAtPole || sites.Any(s => Vector2.Distance(s, cell) < apart) || near.Any(place.Overlaps) || !_plan.IsFree(place)) {
                                continue;
                            }

                            TryAdd(FurnitureType.TrashSite, cell.x, cell.y);
                            sites.Add(cell);
                            if (isBeside) {
                                float y = cell.y - front / 2f, far = side > 0 ? cell.x + size.x - 0.5f - front / 2f : cell.x - 0.5f + front / 2f;
                                _plan.AddTrail(new List<Vector2> { new(far, y), new(point.x + side * (road.Reach - 2f), y) }, front / 2f, true);
                                _plan.Paths.UnionWith(new RectInt(cell.x, cell.y - front, size.x, front).GetCells());
                            }

                            if (--left == 0) {
                                return;
                            }

                            break;
                        }
                    }
                }
            }

            static RectInt Widen(RectInt area, int by) => new(area.xMin - by, area.yMin - by, area.width + 2 * by, area.height + 2 * by);
        }

        private bool TryAdd(FurnitureType type, int x, int y) {
            FurniturePlan item = new() { Type = type, Position = new Vector2Int(x, y) };
            if (!_plan.IsFree(item.Footprint) || type != FurnitureType.RegularTree && _plan.IsTouchingPavilion(item.Drawn)) {
                return false;
            }

            _plan.AddObject(item);
            return true;
        }
    }
}
