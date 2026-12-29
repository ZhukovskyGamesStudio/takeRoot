using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Под полом: от стояков секции прямые ветки к общей трубе вдоль дома, от неё выпуск на улицу
    public class DrainOutlets {
        // Дальше друг от друга стояки в школе уходят в разные выпуски
        private const int MaxGap = 24;

        private readonly HouseNetworkBuilder _network;
        private readonly HouseAxes _axes;
        private readonly Side _side;

        private Dictionary<Vector2Int, WireSides> Under => _network.At(0).Under;

        public DrainOutlets(HouseNetworkBuilder network) {
            _network = network;
            _side = GetSide(network.House);
            _axes = new HouseAxes(network.Bounds, _side is Side.West or Side.East);
        }

        public void LayAll(List<Vector2Int> risers) {
            foreach (List<Vector2Int> section in Split(risers)) {
                Lay(section);
            }
        }

        private IEnumerable<List<Vector2Int>> Split(List<Vector2Int> risers) {
            HousePlan house = _network.House;
            if (house.IsApartments) {
                // Стена между секциями достаётся левой или ближней
                return risers.GroupBy(r => Mathf.Max(0, _axes.GetAlong(r) - _axes.AlongMin - 1) / house.SectionLength).OrderBy(g => g.Key).Select(g => g.ToList());
            }

            List<List<Vector2Int>> groups = new();
            foreach (Vector2Int riser in risers.OrderBy(_axes.GetAlong).ThenBy(_axes.GetAcross)) {
                if (groups.Count == 0 || _axes.GetAlong(riser) - _axes.GetAlong(groups[^1][^1]) > MaxGap) {
                    groups.Add(new List<Vector2Int>());
                }

                groups[^1].Add(riser);
            }

            return groups;
        }

        private void Lay(List<Vector2Int> risers) {
            List<int> across = risers.Select(_axes.GetAcross).OrderBy(a => a).ToList();
            int main = across[(across.Count - 1) / 2], from = risers.Min(_axes.GetAlong), to = risers.Max(_axes.GetAlong);
            HashSet<int> branches = risers.Select(_axes.GetAlong).ToHashSet();
            // Не дальше крайних стояков, поближе к середине и не вплотную к другой ветке
            float GetScore(Vector2Int cell) {
                int along = _axes.GetAlong(cell);
                float outside = Mathf.Max(0, from - along) + Mathf.Max(0, along - to);
                return outside * 3f + Mathf.Abs(along - (from + to) / 2f) + (!branches.Contains(along) && (branches.Contains(along - 1) || branches.Contains(along + 1)) ? 3f : 0f);
            }

            if (InletPlacer.Find(_network.House, _network.Bounds, _side, GetScore) is not { } outlet) {
                return;
            }

            _network.AddInlet(outlet, _side);
            int end = _axes.GetAlong(outlet);
            HouseNetworkBuilder.LayStraight(Under, _axes.At(Mathf.Min(from, end), main), _axes.At(Mathf.Max(to, end), main));
            HouseNetworkBuilder.LayStraight(Under, outlet, _axes.At(end, main));
            foreach (Vector2Int riser in risers) {
                HouseNetworkBuilder.LayStraight(Under, riser, _axes.At(_axes.GetAlong(riser), main));
            }
        }

        // Во двор, а у частного дома к улице: с той стороны и входная дверь
        private static Side GetSide(HousePlan house) {
            PassagePlan door = house.IsPrivate ? house.Passages.Find(p => p.IsEntrance && !house.IsWorkshopEntrance(p)) : null;
            return door != null && door.Area.y > house.Size.y / 2 ? Side.North : house.Entrances;
        }
    }
}
