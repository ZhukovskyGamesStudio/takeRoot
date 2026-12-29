using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Отопление от города: ввод, узел, под полом магистрали вдоль длинных стен, от них стояки у окон и в ванных
    public class CentralHeatPlanner {
        // Магистраль идёт в метре от наружной стены
        private const int ToWall = 2;

        private readonly HouseNetworkBuilder _network;
        private readonly HouseAxes _axes;
        private readonly int[] _mains;

        private Dictionary<Vector2Int, WireSides> Under => _network.At(0).Under;

        public CentralHeatPlanner(HousePlan house) {
            _network = new HouseNetworkBuilder(house, NetworkKind.Heat);
            _axes = new HouseAxes(_network.Bounds, _network.Bounds.height > _network.Bounds.width);
            _mains = new[] { _axes.AcrossMin + ToWall, _axes.AcrossMax - ToWall };
        }

        public void Plan() {
            // В доме с подвалом узел стоит там, оттуда и ввод, и магистрали
            Vector2Int? node = BasementNetworksPlanner.HasMains(_network.House) ? null : new HeatNodePlacer(_network, _axes, _mains[0], _mains[1]).Place();
            if (node == null && !BasementNetworksPlanner.HasMains(_network.House)) {
                return;
            }

            List<HeatRiser> risers = HeatRiser.PlaceAll(_network, new RadiatorFinder(_network).FindAll());
            foreach (HeatRiser riser in risers) {
                _network.AddRiser(riser.Position, riser.Top);
                foreach (RadiatorPlace radiator in riser.Radiators) {
                    HouseNetworkBuilder.LayStraight(_network.At(radiator.Storey).Lines, riser.Position, radiator.Position);
                    HouseNode placed = _network.AddNode(radiator.Storey, HouseNodeType.Radiator, radiator.Position, radiator.Room.Flat, WallItemShapes.Get(WallItemType.Radiator).Height / 2f);
                    placed.Item = radiator.Item;
                }
            }

            List<Vector2Int> places = risers.Select(r => r.Position).ToList();
            places.AddRange(new TowelRailPlacer(_network).PlaceOnRisers(places));
            if (node is { } source) {
                LayMains(source, places);
            }
        }

        private void LayMains(Vector2Int node, IEnumerable<Vector2Int> risers) {
            int feed = _axes.GetAlong(node);
            Dictionary<int, List<int>> ends = new();
            foreach (Vector2Int riser in risers) {
                int along = _axes.GetAlong(riser), across = _axes.GetAcross(riser);
                // У торца труба сначала отходит от стены
                int inner = Mathf.Clamp(along, _axes.AlongMin + ToWall, _axes.AlongMax - ToWall);
                int main = _mains.OrderBy(m => Mathf.Abs(m - across)).First();
                HouseNetworkBuilder.LayStraight(Under, riser, _axes.At(inner, across));
                HouseNetworkBuilder.LayStraight(Under, _axes.At(inner, across), _axes.At(inner, main));
                if (!ends.ContainsKey(main)) {
                    ends[main] = new List<int> { feed };
                }

                ends[main].Add(inner);
            }

            foreach ((int main, List<int> places) in ends) {
                HouseNetworkBuilder.LayStraight(Under, _axes.At(places.Min(), main), _axes.At(places.Max(), main));
                HouseNetworkBuilder.LayStraight(Under, node, _axes.At(feed, main));
            }
        }
    }
}
