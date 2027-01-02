using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Магистрали по улицам: от станции общим стволом, дальше ветками до каждой застроенной клетки
    public class CityMainsPlanner {
        // Опоры ЛЭП не ближе к домам, труба через поле просто обходит постройки
        private const float LineClearance = 20f, PipeClearance = 5f;

        // Труба через пустырь дороже, чем под улицей
        private const float FieldCost = 1.6f;
        private const float DriveCost = 2f, PrivateHeatCost = 2.5f, RuralStormCost = 4f;

        // Ветка не заходит в клетку совсем с краю
        private const int CellInset = 12;

        private static readonly NetworkKind[] Kinds = { NetworkKind.Heat, NetworkKind.MidVoltage, NetworkKind.ColdWater, NetworkKind.Sewer, NetworkKind.Storm, NetworkKind.Gas, NetworkKind.Telecom };

        private readonly CityPlan _plan;
        private readonly HashSet<Vector2Int> _openCells;
        private readonly CityStreetGraph _graph;
        private readonly Dictionary<FacilityKind, int> _facilityNodes = new();
        private readonly Dictionary<Vector2Int, List<CityBuilding>> _buildings;
        private readonly Dictionary<Vector2Int, List<int>> _nodes;

        public CityMainsPlanner(CityPlan plan, HashSet<Vector2Int> openCells) {
            _plan = plan;
            _openCells = openCells;
            _graph = new CityStreetGraph(plan);
            _buildings = plan.Buildings.GroupBy(b => UtilityGrid.GetCell(b.Area.center)).ToDictionary(g => g.Key, g => g.ToList());
            bool[] isReached = _graph.FindReach(FindNearestNode(_plan.Center));
            _nodes = Enumerable.Range(0, _graph.Nodes.Count).Where(n => isReached[n]).GroupBy(n => UtilityGrid.GetCell(_graph.Nodes[n])).ToDictionary(g => g.Key, g => g.ToList());
        }

        public void Plan() {
            AddPowerLines();
            ConnectFacilities();
            foreach (NetworkKind kind in Kinds) {
                // Выпуски в реку и ветки к домам добавляют в граф свои узлы, поэтому дерево — после них
                List<(int, float)> sources = GetSources(kind);
                HashSet<int> targets = GetTargets(kind);
                CityMainTree tree = new(_graph, e => GetCost(kind, e));
                tree.Grow(sources, targets);
                if (kind == NetworkKind.ColdWater) {
                    tree.AddLoops();
                }

                _plan.Utilities.Mains.AddRange(tree.CreateMains(kind));
            }
        }

        // 110 кВ приходит из области, и с ТЭЦ ток идёт на ту же подстанцию
        private void AddPowerLines() {
            const float open = 1.5f, built = 2.5f, water = 1.3f, freeShare = 0.45f, insideCost = 8f;
            Dictionary<Vector2Int, float> town = new RectInt(Vector2Int.zero, _plan.Area.size / UtilityGrid.Size + Vector2Int.one).GetCells().ToDictionary(c => c, GetTownShare);
            CityFacility plant = Find(FacilityKind.HeatPlant), substation = Find(FacilityKind.Substation);
            CityFieldRouter router = new(_plan, LineClearance, _plan.Buildings.Select(b => b.Area).Concat(_plan.Utilities.Facilities.Where(f => f != plant && f != substation).Select(f => f.Area)), p =>
                (_openCells.Contains(UtilityGrid.GetCell(p)) ? open : _plan.Ground.Has(p, GroundFlags.Water) ? water : _plan.Ground.GetBlock(p) == BlockKind.Field ? 1f : built) + Mathf.Max(0f, town[UtilityGrid.GetCell(p)] - freeShare) * insideCost);
            const int step = 100, inset = 1;
            List<(Vector2, float)> edges = new();
            for (int x = inset; x < _plan.Area.width; x += step) {
                edges.Add((new Vector2(x, inset), 0f));
                edges.Add((new Vector2(x, _plan.Area.height - inset), 0f));
            }

            for (int y = inset; y < _plan.Area.height; y += step) {
                edges.Add((new Vector2(inset, y), 0f));
                edges.Add((new Vector2(_plan.Area.width - inset, y), 0f));
            }

            Vector2 target = substation.Area.center;
            AddLine(router.Find(target, edges), null);
            AddLine(router.Find(target, new[] { (plant.Area.center, 0f) }), plant);

            void AddLine(List<Vector2> points, CityFacility from) {
                if (points == null) {
                    return;
                }

                CutAtFence(points, substation.Area);
                points.Reverse();
                if (from != null) {
                    CutAtFence(points, from.Area);
                }

                _plan.Utilities.Mains.Add(new CityMain { Kind = NetworkKind.HighVoltage, Points = points, IsOverhead = true, IsTrunk = true });
            }
        }

        // Какая часть соседних клеток застроена: на краю города около половины, в середине все
        private float GetTownShare(Vector2Int cell) {
            const int reach = 2, side = reach * 2 + 1;
            return new RectInt(cell - Vector2Int.one * reach, Vector2Int.one * side).GetCells().Count(_buildings.ContainsKey) / (float)(side * side);
        }

        // От забора станции до ближайшей улицы, дальше всё идёт под улицами
        private void ConnectFacilities() {
            const float open = 3f, water = 6f, track = 3f;
            foreach (CityFacility facility in _plan.Utilities.Facilities) {
                CityFieldRouter router = new(_plan, PipeClearance, _plan.Buildings.Select(b => b.Area).Concat(_plan.Utilities.Facilities.Where(f => f != facility).Select(f => f.Area)), p =>
                    _openCells.Contains(UtilityGrid.GetCell(p)) ? open : _plan.Ground.Has(p, GroundFlags.Water) ? water : _plan.Ground.Has(p, GroundFlags.Track) ? track : 1f);
                List<int> nodes = _nodes.Values.SelectMany(n => n).Where(n => !IsDriveNode(n)).ToList();
                List<Vector2> points = router.Find(facility.Area.center, nodes.Select(n => (_graph.Nodes[n], 0f)).ToList());
                int target = points == null ? FindNearestNode(facility.Area.center) : nodes.First(n => _graph.Nodes[n] == points[^1]);
                points ??= new List<Vector2> { facility.Area.center, _graph.Nodes[target] };
                CutAtFence(points, facility.Area);
                int gate = _graph.AddNode(points[0]);
                _graph.AddEdge(gate, target, points, null, false);
                _facilityNodes[facility.Kind] = gate;
            }
        }

        // Линия начинается у забора, а не посреди участка
        private static void CutAtFence(List<Vector2> points, RectInt area) {
            while (points.Count > 2 && IsInside(points[1])) {
                points.RemoveAt(0);
            }

            Vector2 inside = points[0], outside = points[1];
            const int steps = 12;
            for (int i = 0; i < steps; i++) {
                Vector2 middle = (inside + outside) / 2f;
                if (IsInside(middle)) {
                    inside = middle;
                } else {
                    outside = middle;
                }
            }

            points[0] = outside;

            bool IsInside(Vector2 point) => point.x > area.xMin && point.x < area.xMax && point.y > area.yMin && point.y < area.yMax;
        }

        private CityFacility Find(FacilityKind kind) => _plan.Utilities.Facilities.Find(f => f.Kind == kind);

        private bool IsDriveNode(int node) => _graph.Links[node].All(e => _graph.Edges[e].Street == null);

        private bool IsKerbed(int node) => _graph.Links[node].Any(e => _graph.Edges[e].Street is { IsRural: false });

        private int FindNearestNode(Vector2 point) => Enumerable.Range(0, _graph.Nodes.Count).OrderBy(n => (_graph.Nodes[n] - point).sqrMagnitude).First();

        private float GetCost(NetworkKind kind, CityGraphEdge edge) {
            if (edge.Street == null) {
                return edge.IsDrive ? DriveCost : FieldCost;
            }

            float cost = edge.Street.Kind <= StreetKind.District ? 1f : 1.25f;
            return kind switch {
                // Через частный сектор тепло ведут, только если иначе никак
                NetworkKind.Heat when _plan.Ground.GetBlock(CityCurve.GetPoint(edge.Points, edge.Length / 2f).point) == BlockKind.Private || edge.Street.IsDirt => cost * PrivateHeatCost,
                NetworkKind.Storm when edge.Street.IsRural => cost * RuralStormCost,
                _ => cost
            };
        }

        private List<(int node, float penalty)> GetSources(NetworkKind kind) {
            if (kind == NetworkKind.Storm) {
                return AddOutlets();
            }

            int source = kind switch {
                NetworkKind.Heat => _facilityNodes[FacilityKind.HeatPlant],
                NetworkKind.MidVoltage => _facilityNodes[FacilityKind.Substation],
                NetworkKind.ColdWater => _facilityNodes[FacilityKind.WaterIntake],
                NetworkKind.Sewer => _facilityNodes[FacilityKind.SewageWorks],
                NetworkKind.Gas => _facilityNodes[FacilityKind.GasGate],
                // Узел связи стоит в центре
                _ => _nodes.Values.SelectMany(n => n).Where(n => !IsDriveNode(n)).OrderBy(n => (_graph.Nodes[n] - _plan.Center).sqrMagnitude).First()
            };
            return new List<(int, float)> { (source, 0f) };
        }

        // Дождевую воду сбрасывают в ближайшую реку или пруд. Каждый лишний выпуск стоит как лишняя труба
        private List<(int, float)> AddOutlets() {
            const float distance = 200f, penalty = 500f;
            List<(int, float)> outlets = new();
            List<Vector2> used = new();
            foreach (int node in _nodes.Values.SelectMany(n => n).Where(IsKerbed).OrderBy(n => n)) {
                Vector2 from = _graph.Nodes[node];
                if (_plan.Ground.Has(from, GroundFlags.Water) || used.Any(u => Vector2.Distance(u, from) < distance) || FindWater(from) is not { } water) {
                    continue;
                }

                used.Add(from);
                int outlet = _graph.AddNode(water);
                _graph.AddEdge(outlet, node, new List<Vector2> { water, from }, null, false);
                outlets.Add((outlet, penalty));
            }

            return outlets;
        }

        private Vector2? FindWater(Vector2 from) {
            const int directions = 16, start = 6, reach = 130, step = 2;
            for (int distance = start; distance <= reach; distance += step) {
                for (int i = 0; i < directions; i++) {
                    float angle = i * 2f * Mathf.PI / directions;
                    Vector2 point = from + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance;
                    if (_plan.Ground.Has(point, GroundFlags.Water) && _plan.Ground.IsFreeLine(from, point, GroundFlags.Building)) {
                        return point;
                    }
                }
            }

            return null;
        }

        private HashSet<int> GetTargets(NetworkKind kind) {
            HashSet<int> targets = new();
            foreach ((Vector2Int cell, List<CityBuilding> buildings) in _buildings.OrderBy(b => b.Key.x).ThenBy(b => b.Key.y)) {
                List<Vector2> consumers = buildings.Where(b => IsConsumer(kind, b)).Select(b => b.Area.center).ToList();
                // Клетку с большим домом на границе снабжают, даже если его середина в соседней
                if (_openCells.Contains(cell) && consumers.Count == 0) {
                    consumers = _plan.Buildings.Where(b => b.Area.Overlaps(UtilityGrid.GetArea(cell)) && IsConsumer(kind, b)).Select(b => b.Area.center).ToList();
                }

                if (consumers.Count == 0) {
                    continue;
                }

                // К будкам, тепловым пунктам и шкафам — каждому своя ветка, остальным хватает одной на клетку
                List<Vector2> stations = buildings.Where(b => IsStation(kind, b)).Select(b => b.Area.center).ToList();
                foreach (List<Vector2> group in stations.Count > 0 ? stations.Select(s => new List<Vector2> { s }) : new[] { consumers }) {
                    if (FindTarget(kind, cell, group) is { } node) {
                        targets.Add(node);
                    }
                }
            }

            foreach ((FacilityKind facility, int node) in _facilityNodes) {
                if (IsFacilityConsumer(kind, facility)) {
                    targets.Add(node);
                }
            }

            return targets;
        }

        private int? FindTarget(NetworkKind kind, Vector2Int cell, List<Vector2> consumers) {
            const float drive = 40f;
            RectInt area = UtilityGrid.GetArea(cell), inner = new(area.position + Vector2Int.one * CellInset, area.size - 2 * CellInset * Vector2Int.one);
            List<int> nodes = _nodes.GetValueOrDefault(cell);
            if (kind == NetworkKind.Storm) {
                nodes = nodes?.Where(IsKerbed).ToList();
            }

            if (nodes == null || nodes.Count == 0) {
                // Улиц в клетке нет: ливнёвке там делать нечего, остальное тянут из соседней
                return kind == NetworkKind.Storm || !_openCells.Contains(cell) ? null : AddSpur(cell, consumers);
            }

            return nodes.OrderBy(n => (inner.Contains(Vector2Int.FloorToInt(_graph.Nodes[n])) ? 0f : 1000f) + (IsDriveNode(n) ? drive : 0f) + consumers.Average(c => Vector2.Distance(c, _graph.Nodes[n]))).First();
        }

        // Ветка без улицы до свободного места у самого близкого дома
        private int AddSpur(Vector2Int cell, List<Vector2> consumers) {
            const int step = 4;
            RectInt area = UtilityGrid.GetArea(cell);
            Vector2 middle = consumers.Aggregate(Vector2.zero, (sum, c) => sum + c) / consumers.Count;
            int from = _nodes.Values.SelectMany(n => n).OrderBy(n => (_graph.Nodes[n] - middle).sqrMagnitude).First();
            Vector2 best = area.center;
            float bestDistance = float.MaxValue;
            for (int x = area.xMin + CellInset; x < area.xMax - CellInset; x += step) {
                for (int y = area.yMin + CellInset; y < area.yMax - CellInset; y += step) {
                    Vector2 point = new(x, y);
                    float distance = (point - _graph.Nodes[from]).sqrMagnitude;
                    if (distance < bestDistance && _plan.Ground.IsFreeLine(_graph.Nodes[from], point, GroundFlags.Building | GroundFlags.Water)) {
                        best = point;
                        bestDistance = distance;
                    }
                }
            }

            int node = _graph.AddNode(best);
            _graph.AddEdge(from, node, new List<Vector2> { _graph.Nodes[from], best }, null, false);
            _nodes[cell] = new List<int> { node };
            return node;
        }

        private static bool IsStation(NetworkKind kind, CityBuilding building) => kind switch {
            NetworkKind.Heat => building.Kind == BuildingKind.HeatPoint,
            NetworkKind.MidVoltage => building.Kind is BuildingKind.Transformer or BuildingKind.TransformerKiosk,
            NetworkKind.Gas => building.Kind == BuildingKind.GasCabinet,
            _ => false
        };

        // Кому что положено
        public static bool IsConsumer(NetworkKind kind, CityBuilding building) {
            bool isPrivate = building.Kind == BuildingKind.PrivateHouse, isSmall = building.Kind is BuildingKind.Shed or BuildingKind.Garage or BuildingKind.Kiosk or BuildingKind.BusStop or BuildingKind.Parking or BuildingKind.Platform or BuildingKind.Monument or BuildingKind.Grandstand;
            bool isWired = building.Kind is BuildingKind.Transformer or BuildingKind.TransformerKiosk or BuildingKind.GasStation or BuildingKind.Church;
            bool isLived = !isSmall && !isWired && building.Kind != BuildingKind.GasCabinet;
            return kind switch {
                NetworkKind.MidVoltage => isLived || isWired,
                NetworkKind.Heat => isLived && !isPrivate && building.Kind != BuildingKind.BoilerHouse && building.Kind != BuildingKind.Warehouse,
                NetworkKind.Gas => CityUtilitiesPlanner.HasGas(building) || building.Kind is BuildingKind.GasCabinet or BuildingKind.BoilerHouse,
                NetworkKind.Storm => !isPrivate && building.Kind is not (BuildingKind.Shed or BuildingKind.Garage or BuildingKind.Church or BuildingKind.GasStation),
                _ => isLived
            };
        }

        private static bool IsFacilityConsumer(NetworkKind kind, FacilityKind facility) => kind switch {
            NetworkKind.MidVoltage => facility is not (FacilityKind.Substation or FacilityKind.HeatPlant),
            NetworkKind.Telecom => true,
            // ТЭЦ топят газом, ей же нужна вода
            NetworkKind.Gas or NetworkKind.ColdWater or NetworkKind.Sewer => facility == FacilityKind.HeatPlant,
            _ => false
        };
    }
}
