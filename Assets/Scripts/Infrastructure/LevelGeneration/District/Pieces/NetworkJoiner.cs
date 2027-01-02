using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Сращивает сети загруженных кусков: шов к шву, ветки кварталов к трубам улиц, провода над перекрёстками. Потом решает, с какой стороны всё приходит
    public class NetworkJoiner {
        private const float Seam = 2.5f;

        private readonly DistrictPlan _plan;
        private readonly Vector2 _toCenter;

        // center — середина города: оттуда всё и приходит
        public NetworkJoiner(DistrictPlan plan, Vector2 center) {
            _plan = plan;
            _toCenter = center;
        }

        public void JoinAll() {
            List<NetworkLine> lines = _plan.Networks.Lines.ToList();
            List<NetworkNode> nodes = _plan.Networks.Nodes.ToList();
            _plan.Networks.Lines.Clear();
            foreach (NetworkKind kind in System.Enum.GetValues(typeof(NetworkKind))) {
                NetworkTree tree = new(kind);
                foreach (NetworkLine line in lines.Where(l => l.Kind == kind)) {
                    NetworkLink link = tree.Add(line.From, line.To, line.Points.ToList());
                    (link.IsOverhead, link.IsTrunk, link.IsStreet) = (line.IsOverhead, line.IsTrunk, line.IsStreet);
                }

                JoinSeams(tree);
                JoinTaps(tree);
                JoinWires(tree, nodes.Where(n => n.Kind == kind && n.Type == NetworkNodeType.Pole));
                tree.Merge();
                Feed(tree);
                _plan.Networks.Lines.AddRange(tree.GetLines());
            }

            _plan.Networks.Nodes.Clear();
            _plan.Networks.Nodes.AddRange(_plan.Networks.Lines.SelectMany(l => new[] { l.From, l.To }).Distinct());
        }

        private static void JoinSeams(NetworkTree tree) {
            List<NetworkNode> seams = tree.Nodes.Where(n => n.Type == NetworkNodeType.Edge).ToList();
            for (int i = 0; i < seams.Count; i++) {
                NetworkNode other = seams.Skip(i + 1).Where(s => Vector2.Distance(s.Position, seams[i].Position) < Seam).OrderBy(s => (s.Position - seams[i].Position).sqrMagnitude).FirstOrDefault();
                if (other != null) {
                    tree.Replace(other, seams[i]);
                    seams[i].Type = NetworkNodeType.Joint;
                    seams.Remove(other);
                }
            }
        }

        private static void JoinTaps(NetworkTree tree) {
            foreach (NetworkNode tap in tree.Nodes.Where(n => n.IsTap).ToList()) {
                tap.IsTap = false;
                (NetworkLink link, float distance, float along) = tree.Links.Where(l => l.IsStreet).Select(l => (l, near: CityCurve.GetNearest(l.Points, tap.Position))).Select(l => (l.l, l.near.distance, l.near.along)).OrderBy(l => l.distance).FirstOrDefault();
                if (link != null && distance < Seam) {
                    tree.Replace(tap, tree.Split(link, along));
                }
            }
        }

        private void JoinWires(NetworkTree tree, IEnumerable<NetworkNode> poles) {
            // Одинокий столб тоже часть линии
            tree.Roots.UnionWith(poles);
            if (tree.Kind == NetworkKind.MidVoltage) {
                new OverheadLinePlanner(_plan).JoinMidVoltage(tree);
            } else if (tree.Kind == NetworkKind.LowVoltage) {
                new PowerLinePlanner(_plan, tree).JoinLines();
            }

            tree.Roots.Clear();
        }

        // Ток приходит от будки, горячая вода из теплового пункта, остальное с того края, где улица важнее
        private void Feed(NetworkTree tree) {
            tree.Roots.UnionWith(tree.Nodes.Where(n => n.Type == NetworkNodeType.Transformer && tree.Kind is NetworkKind.LowVoltage or NetworkKind.Lighting || n.Type == NetworkNodeType.HeatPoint && tree.Kind == NetworkKind.HotWater));
            foreach (HashSet<NetworkNode> part in tree.GetComponents().Where(c => !c.Overlaps(tree.Roots))) {
                NetworkNode source = part.Where(n => n.Type == NetworkNodeType.Edge).OrderByDescending(e => GetStreetWidth(e.Position)).ThenBy(e => (e.Position - _toCenter).sqrMagnitude).FirstOrDefault() ?? AddPoleEdge(tree, part);
                if (source == null) {
                    // Труба нигде не уходит за край: подаём в тот конец, что ближе к центру города
                    source = part.Where(n => n.Type is NetworkNodeType.Joint or NetworkNodeType.Manhole or NetworkNodeType.Hydrant or NetworkNodeType.HeatChamber).OrderBy(n => tree.GetLinks(n).Count()).ThenBy(n => (n.Position - _toCenter).sqrMagnitude).FirstOrDefault();
                }

                if (source != null) {
                    source.IsSource = true;
                    tree.Roots.Add(source);
                }
            }
        }

        private float GetStreetWidth(Vector2 place) => _plan.Roads.Where(r => r.IsStreet && !r.IsTrack).Select(r => (r.Width, CityCurve.GetNearest(r.Points, place).distance)).OrderBy(r => r.distance).Select(r => r.Width).FirstOrDefault();

        // Последний столб линии, от которого провод уходит за карту
        private NetworkNode AddPoleEdge(NetworkTree tree, HashSet<NetworkNode> part) {
            const float step = 40f;
            NetworkNode pole = part.Where(n => n.Type == NetworkNodeType.Pole).OrderBy(n => tree.GetLinks(n).Count(l => l.IsOverhead && l.GetOther(n).Type == NetworkNodeType.Pole)).ThenByDescending(n => (n.Position - (Vector2)_plan.Area.center).sqrMagnitude).FirstOrDefault();
            if (pole == null) {
                return null;
            }

            Vector2 from = tree.GetLinks(pole).Select(l => l.GetOther(pole)).Where(n => n.Type == NetworkNodeType.Pole).Select(n => n.Position).DefaultIfEmpty(_plan.Area.center).First();
            Vector2 place = pole.Position + (pole.Position - from).normalized * step;
            if (tree.Kind == NetworkKind.MidVoltage) {
                new OverheadLinePlanner(_plan).AddEdge(tree, pole, place);
            } else {
                new PowerLinePlanner(_plan, tree).AddEdge(pole, place);
            }

            return part.Count == 0 ? null : tree.Links[^1].A;
        }
    }
}
