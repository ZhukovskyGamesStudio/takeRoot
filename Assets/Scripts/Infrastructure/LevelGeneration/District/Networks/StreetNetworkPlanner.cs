using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Сети одной улицы или одного перекрёстка: трубы и кабели от шва до шва, колодцы, решётки, фонари и провода на столбах
    public class StreetNetworkPlanner {
        // Сначала то, что глубже и шире: люки разных сетей не ложатся друг на друга
        private static readonly NetworkKind[] Kinds = { NetworkKind.Storm, NetworkKind.Sewer, NetworkKind.ColdWater, NetworkKind.Heat, NetworkKind.HotWater, NetworkKind.Gas, NetworkKind.Telecom, NetworkKind.MidVoltage, NetworkKind.LowVoltage, NetworkKind.Lighting };

        private readonly DistrictPlan _plan;
        private readonly CityPiece _piece;
        private readonly StreetNeeds _needs;
        private readonly Dictionary<NetworkKind, NetworkTree> _trees = new();
        private readonly Dictionary<NetworkKind, List<StreetMain>> _mains = new();

        private bool IsCrossroad => _piece.Kind == PieceKind.Crossroad;

        public StreetNetworkPlanner(DistrictPlan plan, CityPiece piece, StreetNeeds needs) {
            _plan = plan;
            _piece = piece;
            _needs = needs;
        }

        public void PlanAll() {
            foreach (NetworkKind kind in Kinds) {
                _mains[kind] = GetMains(kind);
                _trees[kind] = new NetworkTree(kind);
                // У перекрёстка один рукав с трубой: вести её некуда
                if (_mains[kind].Count > (IsCrossroad ? 1 : 0)) {
                    _trees[kind] = StreetNetworks.Connect(kind, _mains[kind]);
                    Bridge(_trees[kind]);
                    _trees[kind].Prune(n => n.Type == NetworkNodeType.Edge || !IsCrossroad);
                }
            }

            AddPoles();
            AddWells(new NetworkWells(_plan, new NetworkGround(_plan)));
            AddThings(NetworkKind.Lighting, NetworkNodeType.Lamp, _plan.Objects.Where(o => o.Type == FurnitureType.Lamppost));
            AddThings(NetworkKind.Lighting, NetworkNodeType.Inlet, _plan.Pavilions.Where(p => !IsKiosk(p)));
            AddThings(NetworkKind.LowVoltage, NetworkNodeType.Inlet, _plan.Pavilions.Where(IsKiosk));
            foreach (NetworkTree tree in _trees.Values) {
                tree.Merge();
                _plan.Networks.Lines.AddRange(tree.Links.Select(l => new NetworkLine { Kind = tree.Kind, From = l.A, To = l.B, Points = l.Points, IsOverhead = l.IsOverhead, IsTrunk = l.IsTrunk, IsStreet = l.IsStreet }));
            }

            HashSet<NetworkNode> known = _plan.Networks.Nodes.ToHashSet();
            _plan.Networks.Nodes.AddRange(_trees.Values.SelectMany(t => t.Nodes).Distinct().Where(known.Add).ToList());
        }

        private static bool IsKiosk(FurniturePlan item) => item.Type is FurnitureType.Kiosk or FurnitureType.KioskModern;

        // По столбам 10 кВ идут там, где нет тротуаров: над перекрёстком их соединят при сборке карты
        private static bool IsOnPoles(CityPiece street, NetworkKind kind) => kind == NetworkKind.MidVoltage && street.Street.IsRural;

        private List<StreetMain> GetMains(NetworkKind kind) {
            List<StreetMain> mains = new();
            foreach (CityPiece street in (IsCrossroad ? _piece.Streets : new List<CityPiece> { _piece }).Where(s => _needs.Get(s).ContainsKey(kind) && !IsOnPoles(s, kind))) {
                (float from, float to) = street.GetSeams();
                bool isTrunk = _needs.Get(street)[kind];
                if (!IsCrossroad) {
                    Add(from, to, street.Start != null, street.End != null);
                    continue;
                }

                if (street.Start == _piece) {
                    Add(0f, from, false, true);
                }

                if (street.End == _piece) {
                    Add(to, CityCurve.GetLength(street.Points), true, false);
                }

                void Add(float start, float end, bool isStartSeam, bool isEndSeam) {
                    const float shortest = 1f;
                    if (end - start < shortest) {
                        return;
                    }

                    RoadLine road = _plan.Roads.Find(r => r.Street == street.Street);
                    List<Vector2> points = CityCurve.Shift(CityCurve.Cut(street.Points, start, end), StreetSection.GetPlace(road, kind)).Select(p => p - _plan.Origin).ToList();
                    mains.Add(new StreetMain { Road = road, Points = points, IsTrunk = isTrunk, IsStartOutside = isStartSeam, IsEndOutside = isEndSeam });
                }
            }

            return mains;
        }

        // Трубы двух улиц не пересеклись: между ними прямой кусок под перекрёстком
        private static void Bridge(NetworkTree tree) {
            while (tree.GetComponents() is { Count: > 1 } parts) {
                HashSet<NetworkNode> part = parts[0];
                List<NetworkLink> others = tree.Links.Where(l => !part.Contains(l.A)).ToList();
                (NetworkNode node, NetworkLink link, float along, float _) = part.SelectMany(n => others.Select(l => (n, l, near: CityCurve.GetNearest(l.Points, n.Position)))).Select(p => (p.n, p.l, p.near.along, p.near.distance + (p.n.Type == NetworkNodeType.Edge ? 100f : 0f))).OrderBy(p => p.Item4).First();
                NetworkNode other = tree.Split(link, along);
                tree.Add(node, other, new List<Vector2> { node.Position, other.Position }).IsStreet = true;
            }
        }

        private void AddPoles() {
            if (IsCrossroad) {
                return;
            }

            PowerLinePlanner wires = new(_plan);
            wires.ConnectStreet(_plan.Roads.Find(r => r.Street == _piece.Street));
            _trees[NetworkKind.LowVoltage].Absorb(wires.Network);
            _plan.Networks.Nodes.AddRange(wires.Poles);
            if (!IsOnPoles(_piece, NetworkKind.MidVoltage) || !_needs.Get(_piece).ContainsKey(NetworkKind.MidVoltage)) {
                return;
            }

            (float from, float to) = _piece.GetSeams();
            RoadLine road = _plan.Roads.Find(r => r.Street == _piece.Street);
            List<Vector2> way = CityCurve.Shift(CityCurve.Cut(_piece.Points, from, to), StreetSection.GetPolePlace(road)).Select(p => p - _plan.Origin).ToList();
            OverheadLinePlanner lines = new(_plan);
            _trees[NetworkKind.MidVoltage] = lines.AddMidVoltage(new List<StreetMain> { new() { Road = road, Points = way } });
            lines.HangMidVoltage();
            _plan.Networks.Nodes.AddRange(lines.Poles);
        }

        private void AddWells(NetworkWells wells) {
            wells.AddStorm(_trees[NetworkKind.Storm], _mains[NetworkKind.Storm]);
            wells.AddSewer(_trees[NetworkKind.Sewer]);
            wells.AddWater(_trees[NetworkKind.ColdWater], !IsCrossroad);
            wells.AddHeat(_trees[NetworkKind.Heat]);
            wells.ShareChambers(_trees[NetworkKind.HotWater], new[] { _trees[NetworkKind.Heat] });
            wells.AddTelecom(_trees[NetworkKind.Telecom]);
        }

        // От кабеля под тротуаром прямой отвод к каждому фонарю, остановке и ларьку
        private void AddThings(NetworkKind kind, NetworkNodeType type, IEnumerable<FurniturePlan> items) {
            NetworkTree tree = _trees[kind];
            foreach (FurniturePlan item in items.Where(i => i.Id == 0).ToList()) {
                Vector2 place = item.Footprint.center - Vector2.one / 2f;
                if (tree.FindNearest(place) is not { link: not null } near) {
                    continue;
                }

                NetworkNode joint = tree.Split(near.link, near.along);
                tree.Add(joint, new NetworkNode { Type = type, Kind = kind, Object = item, Position = place }, new List<Vector2> { joint.Position, place });
            }
        }
    }
}
