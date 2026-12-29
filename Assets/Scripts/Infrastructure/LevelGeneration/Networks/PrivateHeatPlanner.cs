using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Отопление частного дома: от настенного котла в стенах к батареям и полотенцесушителю, на второй этаж стояк
    public class PrivateHeatPlanner {
        private const float BadPlace = 20f, NearOther = 4f;

        private readonly HouseNetworkBuilder _network;

        public PrivateHeatPlanner(HousePlan house) {
            _network = new HouseNetworkBuilder(house, NetworkKind.Heat);
        }

        public void Plan() {
            WallItemPlan boiler = _network.House.WallItems.Find(i => i.Type == WallItemType.Boiler);
            if (boiler == null) {
                return;
            }

            _network.AddItem(0, HouseNodeType.Boiler, boiler);
            List<RadiatorPlace> radiators = new RadiatorFinder(_network).FindAll();
            foreach (RadiatorPlace radiator in radiators) {
                _network.AddNode(radiator.Storey, HouseNodeType.Radiator, radiator.Position, 0, WallItemShapes.Get(WallItemType.Radiator).Height / 2f).Item = radiator.Item;
            }

            new TowelRailPlacer(_network).PlaceAll();
            if (_network.Storeys.Count > 1) {
                _network.AddRiser(FindRiser(boiler.Position, radiators.Where(r => r.Storey > 0).Select(r => r.Position).ToList()), _network.Storeys.Count - 1);
            }

            for (int storey = 0; storey < _network.Storeys.Count; storey++) {
                Lay(storey);
            }
        }

        private void Lay(int storey) {
            HouseNetwork network = _network.At(storey);
            StoreyMap map = _network.Storeys[storey];
            Vector2Int source = network.Nodes.Find(n => n.Type == (storey == 0 ? HouseNodeType.Boiler : HouseNodeType.Riser)).Position;
            PipeRouter router = new(map, source, c => map.GetCost(c, 0));
            foreach (HouseNode node in network.Nodes.Where(n => n.Position != source).OrderBy(n => (n.Position - source).sqrMagnitude).ThenBy(n => n.Position.x).ThenBy(n => n.Position.y).ToList()) {
                router.Lay(node.Position);
            }

            _network.AddLines(storey, router.Lines);
        }

        // Поближе и к котлу, и к батареям наверху, но не вплотную к проводам и воде
        private Vector2Int FindRiser(Vector2Int boiler, List<Vector2Int> radiators) {
            IEnumerable<Vector2Int> water = _network.House.Plumbing?.Points.Select(p => p.Position) ?? Enumerable.Empty<Vector2Int>();
            IEnumerable<Vector2Int> wires = _network.House.Wiring?.Points.Where(p => p.Type is WirePointType.Riser or WirePointType.Panel).Select(p => p.Position) ?? Enumerable.Empty<Vector2Int>();
            List<Vector2Int> taken = water.Concat(wires).ToList();
            float GetScore(Vector2Int cell) {
                float score = (cell - boiler).magnitude + radiators.Sum(r => (r - cell).magnitude) / Mathf.Max(1, radiators.Count);
                score += _network.Storeys.Count(s => s.IsUnderWindow(cell)) * BadPlace;
                return score + (taken.Any(t => (t - cell).sqrMagnitude <= 1) ? NearOther : 0f) + (cell == boiler ? BadPlace : 0f);
            }

            return _network.House.Walls.Where(w => _network.Storeys.All(s => s.IsWall(w))).OrderBy(GetScore).ThenBy(w => w.x).ThenBy(w => w.y).First();
        }
    }
}
