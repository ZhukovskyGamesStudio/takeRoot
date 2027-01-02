using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Дорога к кварталу, до которого от площади не доехать: к гаражам, складам, школе среди частных домов
    public class CityBlockAccess {
        private const float MaxLength = 900f, Inside = 8f, Beside = 16f;

        private readonly CityPlan _plan;
        private readonly HashSet<CityBlock> _hopeless = new(), _served = new();

        // Чем дальше, тем на большее согласны: в обход всего, через чей-то участок, мостом через реку
        private int _effort;
        private const int MaxEffort = 2;

        public CityBlockAccess(CityPlan plan) {
            _plan = plan;
        }

        public void Connect() {
            while (true) {
                // Каждая новая дорога открывает путь и соседям, поэтому всё считается заново
                List<List<Vector2>> roads = FindRoads(out HashSet<CityStreet> reached);
                List<CityBlock> waiting = _plan.Blocks.Where(b => !_hopeless.Contains(b) && !b.Streets.Any(reached.Contains)).ToList();
                if (waiting.Count == 0) {
                    return;
                }

                Vector2[] points = roads.SelectMany(r => r).ToArray();
                (CityBlock block, Vector2 from, Vector2 to, float length) = waiting.Select(b => FindWay(b, points)).OrderBy(w => w.length).First();
                if (length > MaxLength) {
                    if (_effort == MaxEffort) {
                        waiting.ForEach(GiveUp);
                        return;
                    }

                    _effort++;
                    continue;
                }

                // Дорога уже была и не помогла, вторая такая же не поможет
                if (!_served.Add(block)) {
                    GiveUp(block);
                    continue;
                }

                // Улица и так идёт вдоль края, новая дорога не нужна
                if (block.Streets.Count == 0 && length < Beside) {
                    block.Streets.Add(reached.OrderBy(s => CityCurve.GetNearest(s.Points, to).distance).First());
                    continue;
                }

                CityStreet street = new() { Kind = StreetKind.Driveway, IsRural = true, Points = Divide(from, to) };
                block.Streets.Add(street);
                _plan.Streets.Add(street);
                _plan.Ground.DrawLine(street.Points, street.Width, GroundFlags.Street);
                RemoveOnRoad(_plan);
            }
        }

        private static bool IsRemovable(CityBuilding building) => building.Kind is BuildingKind.PrivateHouse or BuildingKind.Shed or BuildingKind.Garage or BuildingKind.Warehouse or BuildingKind.Shop;

        public static void RemoveOnRoad(CityPlan plan) => plan.Buildings.RemoveAll(b => IsRemovable(b) && !plan.Ground.IsFree(new RectInt(b.Area.position - Vector2Int.one, b.Area.size + 2 * Vector2Int.one), GroundFlags.Street));

        private void GiveUp(CityBlock block) {
            _hopeless.Add(block);
            if (block.Kind == BlockKind.Garages) {
                // Гаражей без дороги не бывает
                _plan.Buildings.RemoveAll(b => b.Kind == BuildingKind.Garage && CityCurve.IsInside(block.Outline, b.Area.center));
                block.Kind = BlockKind.Field;
            }
        }

        private List<List<Vector2>> FindRoads(out HashSet<CityStreet> reached) {
            CityStreetGraph graph = new(_plan);
            bool[] reach = graph.FindReach(Enumerable.Range(0, graph.Nodes.Count).OrderBy(n => (graph.Nodes[n] - _plan.Center).sqrMagnitude).First());
            List<CityGraphEdge> edges = graph.Edges.Where(e => e.Street != null && reach[e.From]).ToList();
            reached = edges.Select(e => e.Street).ToHashSet();
            return edges.Select(e => e.Points).ToList();
        }

        // От своей улицы квартала, а если её нет, то от его края
        private (CityBlock block, Vector2 from, Vector2 to, float length) FindWay(CityBlock block, Vector2[] roads) {
            // Ближние дороги могут быть за рекой
            const int tries = 150;
            List<Vector2> gates = block.Streets.Count > 0 ? block.Streets.SelectMany(s => s.Points).ToList() : Enumerable.Range(0, block.Outline.Count).Select(i => Vector2.Lerp(block.Outline[i], block.Outline[(i + 1) % block.Outline.Count], 0.5f)).ToList();
            float inside = block.Streets.Count > 0 || block.Kind == BlockKind.Garages ? 0f : Inside, shortest = float.MaxValue;
            (Vector2 from, Vector2 to) best = default;
            foreach (Vector2 gate in gates) {
                foreach (Vector2 road in roads.Where(r => (r - gate).sqrMagnitude < shortest * shortest).OrderBy(r => (r - gate).sqrMagnitude).Take(tries)) {
                    if (IsFree(gate, road)) {
                        shortest = Vector2.Distance(road, gate);
                        best = (Vector2.MoveTowards(gate, block.Center, inside), road);
                        break;
                    }
                }
            }

            return (block, best.from, best.to, shortest);
        }

        // По всей ширине дороги
        private bool IsFree(Vector2 from, Vector2 to) {
            const int half = 5;
            Vector2 aside = Vector2.Perpendicular((to - from).normalized);
            GroundFlags blockers = _effort == 0 ? GroundFlags.Water | GroundFlags.Building : _effort == 1 ? GroundFlags.Water : GroundFlags.None;
            if (!Enumerable.Range(-half, 2 * half + 1).All(i => _plan.Ground.IsFreeLine(from + aside * i, to + aside * i, blockers))) {
                return false;
            }

            return _effort == 0 || !_plan.Buildings.Any(b => !IsRemovable(b) && IsCrossed(b.Area, from, to, half));
        }

        private static bool IsCrossed(RectInt area, Vector2 from, Vector2 to, float half) {
            const float step = 2f;
            Vector2 min = area.min - Vector2.one * half, max = area.max + Vector2.one * half;
            if (Mathf.Max(from.x, to.x) < min.x || Mathf.Min(from.x, to.x) > max.x || Mathf.Max(from.y, to.y) < min.y || Mathf.Min(from.y, to.y) > max.y) {
                return false;
            }

            int steps = Mathf.CeilToInt(Vector2.Distance(from, to) / step);
            return Enumerable.Range(0, steps + 1).Select(i => Vector2.Lerp(from, to, i / (float)Mathf.Max(1, steps))).Any(p => p.x > min.x && p.x < max.x && p.y > min.y && p.y < max.y);
        }

        private static List<Vector2> Divide(Vector2 from, Vector2 to) {
            const float step = 8f;
            int parts = Mathf.Max(1, Mathf.RoundToInt(Vector2.Distance(from, to) / step));
            return Enumerable.Range(0, parts + 1).Select(i => Vector2.Lerp(from, to, i / (float)parts)).ToList();
        }
    }
}
