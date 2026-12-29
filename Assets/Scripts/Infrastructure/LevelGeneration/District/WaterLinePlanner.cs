using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Вода на улице: труба под проезжей частью и ввод от неё в каждый частный дом. Всё под землёй, видно только в линзе
    public class WaterLinePlanner {
        // Ввод идёт перед домом и заходит под него прямо напротив водомера
        private const float ToTrench = 2f;

        // Труба лежит под ближней к дому полосой, а кабель на обочине
        private const float MainPart = 0.25f;

        private const float MaxKnee = 4f;

        private readonly DistrictPlan _plan;
        private readonly Dictionary<RoadLine, List<Vector2>> _mains = new();

        public WaterLinePlanner(DistrictPlan plan) {
            _plan = plan;
        }

        public void ConnectAll() {
            foreach (PlacedHouse house in _plan.Houses.Where(h => h.Plan.Plumbing != null)) {
                ConnectHouse(house);
            }
        }

        private void ConnectHouse(PlacedHouse house) {
            Vector2 meter = house.Position + house.Plan.Plumbing.Points.Find(p => p.Type == PipePointType.Meter).Position;
            RoadLine street = StreetMain.FindStreet(_plan, meter);
            if (street == null) {
                return;
            }

            Vector2 turn = new(meter.x, house.IsStreetOnNorth ? house.Area.yMax + ToTrench : house.Area.yMin - ToTrench);
            if (!_mains.TryGetValue(street, out List<Vector2> main)) {
                _mains[street] = main = StreetMain.Lay(street, turn, street.Width * MainPart);
                for (int i = 1; i < main.Count; i++) {
                    Add(main[i - 1], main[i], null);
                }
            }

            Vector2 branch = GetBranch(main, turn, house);
            // Почти прямую траншею ведут ровно, а перепад убирают коленом у самой трубы
            Vector2 offset = turn - branch, knee = Mathf.Abs(offset.x) > Mathf.Abs(offset.y) ? new Vector2(branch.x, turn.y) : new Vector2(turn.x, branch.y);
            if ((knee - branch).magnitude is > 0.01f and < MaxKnee) {
                Add(branch, knee, house);
                branch = knee;
            }

            Add(branch, turn, house);
            Add(turn, meter, house);
        }

        // Ближайшее место врезки, от которого траншея не пройдёт под соседним домом
        private Vector2 GetBranch(List<Vector2> main, Vector2 turn, PlacedHouse house) {
            Vector2 nearest = StreetMain.GetNearest(main, turn);
            if (IsClear(nearest, turn, house)) {
                return nearest;
            }

            IEnumerable<Vector2> places = main.Zip(main.Skip(1), (a, b) => Enumerable.Range(0, Mathf.CeilToInt(Vector2.Distance(a, b)) + 1).Select(i => Vector2.MoveTowards(a, b, i))).SelectMany(p => p);
            foreach (Vector2 place in places.OrderBy(p => (p - turn).sqrMagnitude)) {
                if (IsClear(place, turn, house)) {
                    return place;
                }
            }

            return nearest;
        }

        private bool IsClear(Vector2 from, Vector2 to, PlacedHouse house) {
            int steps = Mathf.CeilToInt(Vector2.Distance(from, to) * 2f);
            return Enumerable.Range(0, steps + 1).Select(i => Vector2Int.RoundToInt(Vector2.Lerp(from, to, (float)i / Mathf.Max(1, steps)))).All(c => _plan.Houses.All(h => h == house || !h.Area.Contains(c)));
        }

        private void Add(Vector2 from, Vector2 to, PlacedHouse house) {
            _plan.WaterLines.Add(new StreetLine { From = from, To = to, Part = 1f, House = house, IsUnderground = true });
        }
    }
}
