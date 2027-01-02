using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Переносит готовый план куска в другой план: в окно соседа, в собранную карту. Вещи копируются, сам кусок остаётся нетронутым
    public class PlanCopier {
        private readonly DistrictPlan _to;

        // По постоянным номерам: провод квартала находит здесь столб улицы, которую перенесли раньше
        private readonly Dictionary<int, FurniturePlan> _objects = new();
        private readonly Dictionary<int, PlacedHouse> _houses = new();
        private readonly Dictionary<NetworkNode, NetworkNode> _nodes = new();
        private readonly Dictionary<(FurniturePlan pole, NetworkKind kind), NetworkNode> _poles = new();
        private Vector2Int _shift;

        public PlanCopier(DistrictPlan to) => _to = to;

        public void Add(DistrictPlan from) {
            _shift = from.Origin - _to.Origin;
            foreach (PlacedHouse house in from.Houses) {
                _to.AddHouse(Copy(house));
            }

            foreach (FurniturePlan item in from.Objects.Where(o => new RectInt(o.Footprint.position + _shift, o.Footprint.size).Overlaps(_to.Area))) {
                _to.AddObject(Copy(item));
            }

            AddGround(from);
            AddRoads(from);
            AddYards(from);
            AddNetworks(from);
        }

        private void AddGround(DistrictPlan from) {
            _to.RoadCells.UnionWith(Move(from.RoadCells.Where(from.Owns)).Where(_to.Area.Contains));
            _to.Paths.UnionWith(Move(from.Paths).Where(_to.Area.Contains));
            _to.Passes.UnionWith(Move(from.Passes));
            _to.Whitewashed.UnionWith(Move(from.Whitewashed));
            _to.ApronCells.UnionWith(Move(from.ApronCells));
            _to.Gaps.AddRange(from.Gaps.Select(Move));
            _to.Playgrounds.AddRange(from.Playgrounds.Select(Move));
            _to.Surfaces.AddRange(from.Surfaces.Select(Move));
            _to.Groves.AddRange(from.Groves.Select(Move));
            _to.Gardens.AddRange(from.Gardens.Select(Move));
            _to.Lots.AddRange(from.Lots.Select(Move));
            _to.Grounds.AddRange(from.Grounds.Select(Move));
            _to.Markings.AddRange(from.Markings.Select(m => new Rect(m.position + _shift, m.size)));
            foreach ((RectInt surface, SurfaceKind kind) in from.SurfaceKinds) {
                _to.SurfaceKinds[Move(surface)] = kind;
            }

            _to.Trails.AddRange(from.Trails.Select(t => new TrailLine { Points = Move(t.Points), HalfWidth = t.HalfWidth, IsPaved = t.IsPaved, IsAtKerb = t.IsAtKerb, IsPatch = t.IsPatch }));
            _to.Worn.AddRange(from.Worn.Select(w => new WornGround { From = w.From + _shift, To = w.To + _shift, Radius = w.Radius, Hedged = w.Hedged.Select(Move).ToList() }));
            _to.Aprons.AddRange(from.Aprons.Select(a => new ApronPlan { Blocks = a.Blocks.Select(Move).ToList(), Limit = Move(a.Limit), Width = a.Width, Kind = a.Kind, Seed = a.Seed, Joined = a.Joined, Slab = a.Slab }));
        }

        // Улицы города в каждом окне уже есть, свои только карманы и проезды самого куска
        private void AddRoads(DistrictPlan from) {
            foreach (RoadLine road in from.Roads.Where(r => r.Street == null && r.Drive == null)) {
                RoadLine copy = road.Clone();
                copy.Points = Move(road.Points);
                _to.Roads.Add(copy);
            }

            foreach ((RoadLine road, List<float> places) in from.Zebras) {
                List<float> fresh = places.Where(p => from.Owns(Vector2Int.RoundToInt(CityCurve.GetPoint(road.Points, p).point))).ToList();
                if (fresh.Count > 0 && FindRoad(road) is { } own) {
                    _to.Zebras.TryAdd(own, new List<float>());
                    _to.Zebras[own].AddRange(fresh.Select(p => MoveAlong(road, own, p)));
                }
            }

            foreach ((RoadLine road, List<(float along, int heading)> lines) in from.StopLines) {
                if (FindRoad(road) is { } own) {
                    _to.StopLines.TryAdd(own, new List<(float, int)>());
                    _to.StopLines[own].AddRange(lines.Select(l => (MoveAlong(road, own, l.along), l.heading)));
                }
            }
        }

        private RoadLine FindRoad(RoadLine road) => _to.Roads.Find(r => r.Street == road.Street && road.Street != null);

        // В разных окнах улица начинается с разных мест
        private float MoveAlong(RoadLine from, RoadLine to, float along) => CityCurve.GetNearest(to.Points, CityCurve.GetPoint(from.Points, along).point + _shift).along;

        private void AddYards(DistrictPlan from) {
            _to.Pavilions.AddRange(from.Pavilions.Select(Copy));
            from.Fences.ForEach(f => _to.AddFence(new FencePlan { Area = Move(f.Area), Owner = Copy(f.Owner) }));
            _to.Gates.AddRange(from.Gates.Select(g => new GatePlan { Area = Move(g.Area), IsCar = g.IsCar, IsOpen = g.IsOpen, Owner = Copy(g.Owner), Yard = Copy(g.Yard), Item = Copy(g.Item) }));
            _to.PowerLines.AddRange(from.PowerLines.Select(Copy));
            _to.WaterLines.AddRange(from.WaterLines.Select(Copy));
        }

        private void AddNetworks(DistrictPlan from) {
            _to.Networks.Nodes.AddRange(from.Networks.Nodes.Select(Copy).Where(n => !_to.Networks.Nodes.Contains(n)).ToList());
            _to.Networks.Lines.AddRange(from.Networks.Lines.Select(l => new NetworkLine { Kind = l.Kind, From = Copy(l.From), To = Copy(l.To), Points = Move(l.Points), IsOverhead = l.IsOverhead, IsTrunk = l.IsTrunk, IsStreet = l.IsStreet }));
        }

        private StreetLine Copy(StreetLine line) => new() {
            From = line.From + _shift, To = line.To + _shift, Sag = line.Sag, FromHeight = line.FromHeight, ToHeight = line.ToHeight, FromPole = Copy(line.FromPole), ToPole = Copy(line.ToPole), Part = line.Part,
            House = Copy(line.House), IsUnderground = line.IsUnderground, Meter = line.Meter + _shift
        };

        private FurniturePlan Copy(FurniturePlan item) {
            if (item == null) {
                return null;
            }

            if (!_objects.TryGetValue(item.Id, out FurniturePlan copy)) {
                _objects[item.Id] = copy = new FurniturePlan { Type = item.Type, Position = item.Position + _shift, Id = item.Id, IsMirrored = item.IsMirrored, Wall = item.Wall, View = item.View, Shift = item.Shift, Lift = item.Lift };
            }

            return copy;
        }

        // Комнаты внутри дома считаются от его угла, поэтому сам план дома общий
        private PlacedHouse Copy(PlacedHouse house) {
            if (house == null) {
                return null;
            }

            if (!_houses.TryGetValue(house.Id, out PlacedHouse copy)) {
                _houses[house.Id] = copy = new PlacedHouse {
                    Plan = house.Plan, Position = house.Position + _shift, Id = house.Id, Street = house.Street, Plot = Move(house.Plot), Grounds = house.Grounds.width > 0 ? Move(house.Grounds) : default, StreetName = house.StreetName, Number = house.Number,
                    StyleNumber = house.StyleNumber, Yard = house.Yard, FenceNumber = house.FenceNumber, HasCanopy = house.HasCanopy
                };
            }

            return copy;
        }

        private NetworkNode Copy(NetworkNode node) {
            if (node.Type == NetworkNodeType.Pole && _poles.TryGetValue((Copy(node.Object), node.Kind), out NetworkNode pole)) {
                return pole;
            }

            if (!_nodes.TryGetValue(node, out NetworkNode copy)) {
                _nodes[node] = copy = new NetworkNode { Type = node.Type, Kind = node.Kind, Position = node.Position + _shift, House = Copy(node.House), Object = Copy(node.Object), IsSource = node.IsSource, HasSwitch = node.HasSwitch, IsTap = node.IsTap };
                if (node.Type == NetworkNodeType.Pole) {
                    _poles[(copy.Object, copy.Kind)] = copy;
                }
            }

            return copy;
        }

        private RectInt Move(RectInt area) => new(area.position + _shift, area.size);

        private List<Vector2> Move(List<Vector2> points) => points.Select(p => p + _shift).ToList();

        private IEnumerable<Vector2Int> Move(IEnumerable<Vector2Int> cells) => cells.Select(c => c + _shift);
    }
}
