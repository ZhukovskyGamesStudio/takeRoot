using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Стояк отопления и батареи, которые на нём висят
    public class HeatRiser {
        // Дальше трубу к батарее не тянут: ставят ещё один стояк
        private const int MaxSpan = 7;
        private const float BadPlace = 20f, NearOther = 5f;

        public Vector2Int Position { get; private set; }
        public List<RadiatorPlace> Radiators { get; private set; }

        public int Top => Radiators.Max(r => r.Storey);

        public static List<HeatRiser> PlaceAll(HouseNetworkBuilder network, List<RadiatorPlace> places) {
            List<HeatRiser> risers = new();
            foreach (var wall in places.GroupBy(p => (p.Side, p.Line)).OrderBy(g => g.Key.Line).ThenBy(g => g.Key.Side)) {
                List<RadiatorPlace> rest = wall.OrderBy(p => p.Along).ThenBy(p => p.Storey).ToList();
                while (rest.Count > 0) {
                    HeatRiser riser = Place(network, risers, rest.Where(p => p.Along - rest[0].Along <= MaxSpan && AreBeside(network.House, rest[0], p)).ToList());
                    risers.Add(riser);
                    rest.RemoveAll(riser.Radiators.Contains);
                }
            }

            return risers;
        }

        // Через стену к соседям подводку не ведут, а в школе один стояк в перегородке греет два класса
        private static bool AreBeside(HousePlan house, RadiatorPlace a, RadiatorPlace b) => house.IsApartments ? a.From < b.To && b.From < a.To : a.From <= b.To && b.From <= a.To;

        private static HeatRiser Place(HouseNetworkBuilder network, List<HeatRiser> others, List<RadiatorPlace> radiators) {
            while (true) {
                (Vector2Int position, float score) = FindBest(network, others, radiators);
                int last = radiators.Max(r => r.Along);
                if (score < BadPlace || radiators.All(r => r.Along == last)) {
                    return new HeatRiser { Position = position, Radiators = radiators };
                }

                radiators = radiators.Where(r => r.Along < last).ToList();
            }
        }

        private static (Vector2Int, float) FindBest(HouseNetworkBuilder network, List<HeatRiser> others, List<RadiatorPlace> radiators) {
            int from = radiators.Max(r => r.From), to = radiators.Min(r => r.To), top = radiators.Max(r => r.Storey), line = radiators[0].Line;
            (Vector2Int, float) best = (radiators[0].Position, float.MaxValue);
            for (int along = from; along <= to; along++) {
                Vector2Int cell = radiators[0].IsSideWall ? new Vector2Int(line, along) : new Vector2Int(along, line);
                float score = 0f;
                for (int storey = 0; storey <= top; storey++) {
                    StoreyMap map = network.Storeys[storey];
                    score += !map.IsWall(cell) ? BadPlace * 100f : map.IsUnderWindow(cell) ? BadPlace : 0f;
                }

                foreach (RadiatorPlace radiator in radiators) {
                    int distance = Mathf.Abs(radiator.Along - along);
                    score += (float)distance / radiators.Count + (distance < 2 ? BadPlace : 0f);
                }

                score += others.Any(o => (o.Position - cell).sqrMagnitude <= 1) ? NearOther : 0f;
                if (score < best.Item2) {
                    best = (cell, score);
                }
            }

            return best;
        }
    }
}
