using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // То, что от подземных сетей видно на улице: колодцы, тепловые камеры, гидранты и решётки у бордюра
    public class NetworkWells {
        private const float YardStep = 70f, StreetStep = 100f, HydrantStep = 200f, TelecomStep = 140f, GrateStep = 110f;

        private readonly DistrictPlan _plan;
        private readonly NetworkGround _ground;

        // Колодцы, которым не нашлось места под люк
        public List<NetworkNode> Hidden { get; } = new();

        public NetworkWells(DistrictPlan plan, NetworkGround ground) {
            _plan = plan;
            _ground = ground;
        }

        // Колодец на каждом повороте, ответвлении и выпуске, а на прямой не реже нормы
        public void AddSewer(NetworkTree tree) {
            const float outlet = 7f, lastOutlet = 14f;
            AddAtTurns(tree);
            foreach (NetworkNode node in tree.Nodes.Where(n => n.Type == NetworkNodeType.Joint).ToList()) {
                OpenOrBeside(tree, node, NetworkNodeType.Manhole);
            }

            foreach (NetworkLink link in tree.Links.Where(l => l.A.Type == NetworkNodeType.Inlet || l.B.Type == NetworkNodeType.Inlet).ToList()) {
                float length = link.Length;
                if (length > lastOutlet) {
                    AddAlong(tree, link, link.A.Type == NetworkNodeType.Inlet ? outlet : length - outlet, NetworkNodeType.Manhole, 6f);
                }
            }

            foreach (NetworkLink link in tree.Links.ToList()) {
                AddEvenly(tree, link, link.IsStreet ? StreetStep : YardStep, NetworkNodeType.Manhole);
            }
        }

        // Точно на месте люк не лёг: разметка, бордюр или соседний люк. Колодец рядом, на одной из труб
        private bool AddBeside(NetworkTree tree, NetworkNode node, NetworkNodeType type) {
            const float beside = 6f, shift = 6f;
            foreach (NetworkLink link in tree.GetLinks(node).OrderByDescending(l => l.IsStreet).ToList()) {
                if (AddAlong(tree, link, link.A == node ? beside : link.Length - beside, type, shift) != null) {
                    return true;
                }
            }

            return false;
        }

        private void OpenOrBeside(NetworkTree tree, NetworkNode node, NetworkNodeType type) {
            if (!Open(node, type) && node.Type == NetworkNodeType.Joint && AddBeside(tree, node, type)) {
                Hidden.Remove(node);
            }
        }

        private static void AddAtTurns(NetworkTree tree) {
            const float bend = 20f;
            for (int i = 0; i < tree.Links.Count; i++) {
                NetworkLink link = tree.Links[i];
                float along = 0f;
                for (int j = 1; j < link.Points.Count - 1; j++) {
                    along += Vector2.Distance(link.Points[j - 1], link.Points[j]);
                    if (Vector2.Angle(link.Points[j] - link.Points[j - 1], link.Points[j + 1] - link.Points[j]) > bend) {
                        tree.Split(link, along);
                        break;
                    }
                }
            }
        }

        // Задвижка стоит на ветке сразу за врезкой в уличную трубу, поэтому закрывает только её. Во дворе — в самом разветвлении
        public void AddWater(NetworkTree tree, bool hasHydrants = false) {
            // Врезка под чужой улицей: люк на ветке уже на своей земле
            const float toMain = 5f, shift = 40f;
            foreach (NetworkNode node in tree.Nodes.Where(n => n.Type == NetworkNodeType.Joint && tree.GetLinks(n).Count() > 2).ToList()) {
                List<NetworkLink> near = tree.GetLinks(node).ToList(), branches = near.Where(l => !l.IsStreet).ToList();
                if (branches.Count == 0 || branches.Count == near.Count) {
                    node.HasSwitch = Open(node, NetworkNodeType.Manhole);
                    continue;
                }

                foreach (NetworkLink branch in branches.Where(b => b.Length > 2f * toMain)) {
                    if (AddAlong(tree, branch, branch.A == node ? toMain : branch.Length - toMain, NetworkNodeType.Manhole, shift) is { } well) {
                        well.HasSwitch = true;
                    }
                }
            }

            if (!hasHydrants) {
                return;
            }

            // Пожарные подключаются прямо к уличной трубе
            foreach (List<NetworkLink> street in GetStreets(tree)) {
                float length = street.Sum(l => l.Length);
                int count = Mathf.CeilToInt(length / HydrantStep);
                for (int i = 0; i < count; i++) {
                    AddOnStreet(tree, street, length * (i + 0.5f) / count, NetworkNodeType.Hydrant, HydrantStep / 4f);
                }
            }
        }

        public void AddHeat(NetworkTree tree) {
            const float beside = 5f, maxShift = 40f;
            foreach (NetworkNode node in tree.Nodes.Where(n => n.Type == NetworkNodeType.Joint && tree.GetLinks(n).Count() > 2).ToList()) {
                node.HasSwitch = Open(node, NetworkNodeType.HeatChamber);
                if (!node.HasSwitch && !_plan.Owns(Vector2Int.RoundToInt(node.Position)) && tree.GetLinks(node).FirstOrDefault(l => !l.IsStreet) is { } branch && AddAlong(tree, branch, branch.A == node ? beside : branch.Length - beside, NetworkNodeType.HeatChamber, maxShift) is { } chamber) {
                    chamber.HasSwitch = true;
                }
            }
        }

        // Горячая вода ветвится в той же камере, что и отопление
        public void ShareChambers(NetworkTree hot, IEnumerable<NetworkTree> heat) {
            const float near = 4.5f;
            List<NetworkNode> chambers = heat.SelectMany(t => t.Nodes).Where(n => n.Type == NetworkNodeType.HeatChamber).Distinct().ToList();
            foreach (NetworkNode node in hot.Nodes.Where(n => n.Type == NetworkNodeType.Joint && hot.GetLinks(n).Count() > 2).ToList()) {
                NetworkNode chamber = chambers.Where(c => Vector2.Distance(c.Position, node.Position) < near).OrderBy(c => Vector2.Distance(c.Position, node.Position)).FirstOrDefault();
                if (chamber != null && !hot.GetLinks(chamber).Any()) {
                    foreach (NetworkLink link in hot.GetLinks(node).ToList()) {
                        (link.A, link.B) = (link.A == node ? chamber : link.A, link.B == node ? chamber : link.B);
                    }
                } else if (chamber == null) {
                    node.HasSwitch = Open(node, NetworkNodeType.HeatChamber);
                }
            }
        }

        public void AddTelecom(NetworkTree tree) {
            foreach (NetworkNode node in tree.Nodes.Where(n => n.Type == NetworkNodeType.Joint && tree.GetLinks(n).Count() > 2).ToList()) {
                OpenOrBeside(tree, node, NetworkNodeType.Manhole);
            }

            foreach (NetworkLink link in tree.Links.Where(l => l.IsStreet).ToList()) {
                AddEvenly(tree, link, TelecomStep, NetworkNodeType.Manhole);
            }
        }

        // Парами по обе стороны: перед перекрёстком, где вода собирается, и дальше через равные куски
        public void AddStorm(NetworkTree tree, IEnumerable<StreetMain> mains) {
            const float beforeCrossing = 9f, atEdge = 24f, shortest = 45f, maxShift = 16f;
            foreach (StreetMain main in mains.Where(m => m.Road.HasSidewalks)) {
                RoadLine road = main.Road;
                float from = CityCurve.GetNearest(road.Points, main.Points[0]).along, to = CityCurve.GetNearest(road.Points, main.Points[^1]).along;
                (from, to) = (Mathf.Min(from, to), Mathf.Max(from, to));
                List<float> places = new();
                foreach (RoadLine other in _plan.Roads.Where(r => r != road && r.IsPaved && !r.IsTrack && !r.IsCourt)) {
                    foreach (Vector2 end in new[] { other.Points[0], other.Points[^1] }) {
                        (float distance, float along) = CityCurve.GetNearest(road.Points, end);
                        if (distance < 2f && along > from && along < to) {
                            places.AddRange(new[] { along - other.Width / 2f - beforeCrossing, along + other.Width / 2f + beforeCrossing });
                        }
                    }
                }

                places.AddRange(new[] { from + atEdge, to - atEdge });
                List<float> kept = new();
                foreach (float place in places.Where(p => p > from + beforeCrossing && p < to - beforeCrossing).OrderBy(p => p)) {
                    if (kept.Count == 0 || place - kept[^1] >= shortest) {
                        int gaps = kept.Count == 0 ? 1 : Mathf.CeilToInt((place - kept[^1]) / GrateStep);
                        float start = kept.Count == 0 ? place : kept[^1];
                        kept.AddRange(Enumerable.Range(1, gaps).Select(i => Mathf.Lerp(start, place, i / (float)gaps)));
                    }
                }

                foreach (float place in kept) {
                    for (float shift = 0f; shift < maxShift; shift += 1f) {
                        if (TryAddGrates(tree, road, place + shift) || TryAddGrates(tree, road, place - shift)) {
                            break;
                        }
                    }
                }
            }

            foreach (NetworkNode node in tree.Nodes.Where(n => n.Type == NetworkNodeType.Joint && tree.GetLinks(n).Count() > 2).ToList()) {
                Open(node, NetworkNodeType.Manhole);
            }
        }

        private bool TryAddGrates(NetworkTree tree, RoadLine road, float along) {
            const float toKerb = 0.7f, reach = 1.5f;
            (Vector2 middle, Vector2 direction) = CityCurve.GetPoint(road.Points, along);
            Vector2 normal = Vector2.Perpendicular(direction);
            Vector2[] sides = { middle + normal * (road.Width / 2f - toKerb), middle - normal * (road.Width / 2f - toKerb) };
            if (!sides.All(IsGratePlace)) {
                return false;
            }

            Vector2 onMain = middle + normal * StreetSection.GetPlace(road, NetworkKind.Storm);
            (NetworkLink link, float at, float distance) = tree.FindNearest(onMain);
            if (link == null || distance > reach || !_ground.IsHatchFree(CityCurve.GetPoint(link.Points, at).point)) {
                return false;
            }

            NetworkNode joint = tree.Split(link, at);
            foreach (Vector2 side in sides) {
                NetworkNode grate = new() { Type = NetworkNodeType.DrainGrate, Kind = NetworkKind.Storm, Position = side };
                tree.Add(joint, grate, new List<Vector2> { joint.Position, side });
                _ground.AddHatch(side);
            }

            return true;
        }

        // У сплошного бордюра: не на переходе, не в выезде и не под машиной
        private bool IsGratePlace(Vector2 point) {
            const float toOther = 2f, toZebra = ZebraPlanner.Width / 2f + 1.5f;
            Vector2Int cell = Vector2Int.RoundToInt(point);
            const int inside = 3;
            RectInt area = new(_plan.Area.xMin + inside, _plan.Area.yMin + inside, _plan.Area.width - 2 * inside, _plan.Area.height - 2 * inside);
            return area.Contains(cell) && _plan.Owns(cell) && _plan.Roads.Count(r => r.IsPaved && CityCurve.IsNear(r.Points, point, r.Width / 2f + toOther)) == 1 && !_plan.Lots.Any(l => l.Contains(cell)) &&
                   !_plan.Zebras.Any(z => z.Value.Any(a => Vector2.Distance(CityCurve.GetPoint(z.Key.Points, a).point, point) < z.Key.Width / 2f + 1f && Mathf.Abs(CityCurve.GetNearest(z.Key.Points, point).along - a) < toZebra)) && !IsUnderThing(cell);
        }

        private bool IsUnderThing(Vector2Int cell) {
            foreach (FurniturePlan item in _plan.Objects) {
                RectInt area = item.Footprint;
                if (cell.x >= area.xMin - 1 && cell.x <= area.xMax && cell.y >= area.yMin - 1 && cell.y <= area.yMax) {
                    return true;
                }
            }

            return false;
        }

        // Улица целиком: куски одной трубы подряд
        private static IEnumerable<List<NetworkLink>> GetStreets(NetworkTree tree) {
            List<NetworkLink> left = tree.Links.Where(l => l.IsStreet).ToList();
            while (left.Count > 0) {
                List<NetworkLink> street = new() { left[0] };
                left.RemoveAt(0);
                while (left.Find(l => IsNext(street[^1], l, street[^1].B)) is { } next) {
                    left.Remove(next);
                    street.Add(next);
                }

                while (left.Find(l => IsNext(l, street[0], l.B)) is { } previous) {
                    left.Remove(previous);
                    street.Insert(0, previous);
                }

                yield return street;
            }

            static bool IsNext(NetworkLink a, NetworkLink b, NetworkNode node) {
                const float bend = 40f;
                return a.B == node && b.A == node && Vector2.Angle(a.Points[^1] - a.Points[^2], b.Points[1] - b.Points[0]) < bend;
            }
        }

        private void AddOnStreet(NetworkTree tree, List<NetworkLink> street, float along, NetworkNodeType type, float maxShift) {
            foreach (NetworkLink link in street) {
                float length = link.Length;
                if (along <= length) {
                    AddAlong(tree, link, along, type, maxShift);
                    return;
                }

                along -= length;
            }
        }

        private void AddEvenly(NetworkTree tree, NetworkLink link, float step, NetworkNodeType type) {
            const float spare = 0.3f;
            float length = link.Length;
            int gaps = Mathf.CeilToInt(length / step);
            for (int i = 1; i < gaps; i++) {
                // После разреза у куска остаётся ближняя часть, поэтому делим с конца
                AddAlong(tree, link, length * (gaps - i) / gaps, type, step * spare);
            }
        }

        // Ближайшее к нужному место на куске, куда ляжет люк
        private NetworkNode AddAlong(NetworkTree tree, NetworkLink link, float along, NetworkNodeType type, float maxShift) {
            const float toEnd = 3f;
            float length = link.Length;
            for (float shift = 0f; shift <= maxShift; shift += 0.5f) {
                foreach (float place in new[] { along - shift, along + shift }) {
                    if (place > toEnd && place < length - toEnd && _ground.IsHatchFree(CityCurve.GetPoint(link.Points, place).point, type == NetworkNodeType.HeatChamber)) {
                        NetworkNode node = tree.Split(link, place);
                        Open(node, type);
                        return node;
                    }
                }
            }

            return null;
        }

        private bool Open(NetworkNode node, NetworkNodeType type) {
            if (node.Type != NetworkNodeType.Joint) {
                return false;
            }

            if (!_ground.IsHatchFree(node.Position, type == NetworkNodeType.HeatChamber)) {
                Hidden.Add(node);
                return false;
            }

            node.Type = type;
            _ground.AddHatch(node.Position);
            return true;
        }
    }
}
