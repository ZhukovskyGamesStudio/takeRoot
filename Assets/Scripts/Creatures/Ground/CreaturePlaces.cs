using System.Collections.Generic;
using System.Linq;
using LevelGeneration;
using UnityEngine;

namespace Survival {
    // Куда существам пойти: привычные места, случайная точка вокруг, край карты
    public class CreaturePlaces {
        private const int Tries = 40, NearRadius = 6, Search = 6, LawnStep = 6;

        private static readonly Vector2Int[] Sides = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };

        private readonly DistrictPlan _plan;
        private readonly GiantMap _map;
        private readonly Dictionary<PlaceKind, List<Vector2Int>> _places = new();

        public Vector2 Settlement { get; }

        public CreaturePlaces(DistrictPlan plan, GiantMap map) {
            _plan = plan;
            _map = map;
            Settlement = plan?.StartHouse?.Area.center ?? map.Area.center;
        }

        public IReadOnlyList<Vector2Int> Get(PlaceKind kind) {
            if (!_places.TryGetValue(kind, out List<Vector2Int> places)) {
                IEnumerable<Vector2> centers = _plan == null ? Enumerable.Empty<Vector2>() : FindCenters(kind);
                _places[kind] = places = centers.Select(FindFree).Where(c => c != null).Select(c => c.Value).Distinct().ToList();
            }

            return places;
        }

        private IEnumerable<Vector2> FindCenters(PlaceKind kind) => kind switch {
            PlaceKind.Entrances => _plan.Houses.Where(h => h != _plan.StartHouse).SelectMany(GetEntrances),
            PlaceKind.Trash => GetObjects(FurnitureType.TrashSite, FurnitureType.GarbageContainer, FurnitureType.GarbageBin, FurnitureType.StreetBin),
            PlaceKind.Playgrounds => _plan.Playgrounds.Select(p => p.center),
            PlaceKind.Pavilions => _plan.Pavilions.Select(p => p.Footprint.center),
            PlaceKind.Yards => _plan.Houses.SelectMany(GetEntrances).Concat(GetObjects(FurnitureType.Bench, FurnitureType.Woodpile, FurnitureType.Clothesline, FurnitureType.CarpetRack)),
            PlaceKind.Lawns => _plan.Groves.Concat(_plan.Gardens).SelectMany(GetGrid),
            _ => GetObjects(FurnitureType.RegularTree, FurnitureType.Birch)
        };

        private static IEnumerable<Vector2> GetEntrances(PlacedHouse house) => house.Plan.Passages.Where(p => p.IsEntrance).Select(p => house.Position + p.Area.center + (Vector2)p.Outside.GetDirection() * 3f);

        private IEnumerable<Vector2> GetObjects(params FurnitureType[] types) => _plan.Objects.Where(o => types.Contains(o.Type)).Select(o => new Vector2(o.Footprint.center.x, o.Footprint.yMin - 1f));

        private static IEnumerable<Vector2> GetGrid(RectInt area) {
            for (int x = area.xMin + LawnStep / 2; x < area.xMax; x += LawnStep) {
                for (int y = area.yMin + LawnStep / 2; y < area.yMax; y += LawnStep) {
                    yield return new Vector2(x, y);
                }
            }
        }

        private Vector2Int? FindFree(Vector2 center) {
            Vector2Int cell = Vector2Int.RoundToInt(center);
            for (int down = 0; down <= Search; down++) {
                foreach (int side in new[] { 0, -down, down }) {
                    Vector2Int place = cell + new Vector2Int(side, -down);
                    if (_map.IsOutdoors(place) && !_map.IsTight(place) && !_map.IsEdge(place)) {
                        return place;
                    }
                }
            }

            return null;
        }

        // Привычное место не дальше radius. from не даёт выбрать то, у которого уже стоит
        public Vector2Int? PickHabit(IReadOnlyList<PlaceKind> kinds, Vector2 middle, float radius, Vector2 from, float minDistance = 2f) {
            Vector2Int? picked = null;
            int count = 0;
            foreach (PlaceKind kind in kinds) {
                foreach (Vector2Int place in Get(kind)) {
                    if (Vector2.Distance(place, middle) < radius && Vector2.Distance(place, from) > minDistance && Random.Range(0, ++count) == 0) {
                        picked = place;
                    }
                }
            }

            return picked;
        }

        // shyDistance — насколько держится от поселения. canBeAtEdge — только что пришли из-за края
        public Vector2Int? PickAround(Vector2 middle, float radius, HashSet<Vector2Int> avoided, float shyDistance = 0f, bool canBeAtEdge = false) {
            for (int i = 0; i < Tries; i++) {
                Vector2Int cell = Vector2Int.RoundToInt(middle + Random.insideUnitCircle * radius);
                if (Vector2.Distance(cell, Settlement) >= shyDistance && avoided?.Contains(cell) != true && _map.IsOutdoors(cell) && !_map.IsTight(cell) && (canBeAtEdge || !_map.IsEdge(cell))) {
                    return cell;
                }
            }

            return null;
        }

        // Шум был в доме — подойдёт к стене снаружи
        public Vector2Int? FindOutside(Vector2Int cell, HashSet<Vector2Int> avoided, int radius = NearRadius) {
            Vector2Int? best = null;
            int bestDistance = int.MaxValue;
            for (int x = -radius; x <= radius; x++) {
                for (int y = -radius; y <= radius; y++) {
                    Vector2Int offset = new(x, y);
                    if (offset.sqrMagnitude < bestDistance && avoided?.Contains(cell + offset) != true && _map.IsOutdoors(cell + offset) && !_map.IsEdge(cell + offset)) {
                        best = cell + offset;
                        bestDistance = offset.sqrMagnitude;
                    }
                }
            }

            return best;
        }

        // Ближний край карты, до которого можно дойти
        public Vector2Int PickExit(Vector2Int from, HashSet<Vector2Int> avoided) {
            Queue<Vector2Int> queue = new(new[] { from });
            HashSet<Vector2Int> seen = new() { from };
            while (queue.Count > 0) {
                Vector2Int cell = queue.Dequeue();
                if (IsBorder(cell)) {
                    return cell;
                }

                foreach (Vector2Int side in Sides) {
                    Vector2Int next = cell + side;
                    bool isLeaving = avoided?.Contains(cell) == true || avoided?.Contains(next) != true;
                    if (isLeaving && _map.IsFree(next) && (_map.IsOutdoors(next) || !_map.IsOutdoors(cell)) && seen.Add(next)) {
                        queue.Enqueue(next);
                    }
                }
            }

            return from;
        }

        // Откуда приходят новые: уличная клетка у края
        public Vector2Int? PickEntry() {
            RectInt area = _map.Area;
            for (int i = 0; i < Tries; i++) {
                int x = Random.Range(area.xMin, area.xMax), y = Random.Range(area.yMin, area.yMax);
                Vector2Int cell = Random.Range(0, 4) switch {
                    0 => new Vector2Int(area.xMin, y),
                    1 => new Vector2Int(area.xMax - 1, y),
                    2 => new Vector2Int(x, area.yMin),
                    _ => new Vector2Int(x, area.yMax - 1)
                };
                if (_map.IsOutdoors(cell)) {
                    return cell;
                }
            }

            return null;
        }

        private bool IsBorder(Vector2Int cell) {
            RectInt area = _map.Area;
            return cell.x == area.xMin || cell.y == area.yMin || cell.x == area.xMax - 1 || cell.y == area.yMax - 1;
        }
    }
}
