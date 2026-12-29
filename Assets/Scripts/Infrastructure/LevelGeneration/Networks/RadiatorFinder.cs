using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Где в доме стоят батареи: под каждым окном, видно их или нет, внизу лестницы и в зале супермаркета
    public class RadiatorFinder {
        private const int Width = 3;

        private readonly HouseNetworkBuilder _network;

        public RadiatorFinder(HouseNetworkBuilder network) {
            _network = network;
        }

        public List<RadiatorPlace> FindAll() {
            List<RadiatorPlace> places = Enumerable.Range(0, _network.Storeys.Count).SelectMany(FindUnderWindows).ToList();
            HousePlan house = _network.House;
            if (house.IsApartments) {
                // В подъезде греет одна батарея внизу
                places.RemoveAll(p => p.Room.Type == RoomType.Stairwell && p.Storey > 0 && p.Item == null);
                foreach (RoomPlan stairwell in house.Rooms.Where(r => r.Type == RoomType.Stairwell && !places.Any(p => p.Storey == 0 && p.Room == r)).ToList()) {
                    if (PlaceInStairwell(stairwell) is { } place) {
                        places.Add(place);
                    }
                }
            }

            if (house.IsSupermarket) {
                places.AddRange(FindInHall(house.Rooms.Find(r => r.Type == RoomType.Shop)));
            }

            return places;
        }

        private IEnumerable<RadiatorPlace> FindUnderWindows(int storey) {
            StoreyMap map = _network.Storeys[storey];
            foreach (WindowPlan window in map.Plan.Windows) {
                Vector2Int middle = window.Position + Vector2Int.right * (WindowPlan.Width / 2);
                Side side = window.IsSeenFromOutside ? Side.South : Side.North;
                if (map.GetRoom(middle - InletPlacer.GetOutside(side)) is { } room) {
                    WallItemPlan item = map.Plan.WallItems.Find(i => i.Type == WallItemType.Radiator && i.Position == window.Position);
                    yield return new RadiatorPlace { Storey = storey, Room = room, Position = middle, Side = side, Item = item };
                }
            }

            foreach (RectInt window in map.Plan.SideWindows) {
                Vector2Int middle = window.position + Vector2Int.up * (WindowPlan.Width / 2);
                foreach (Side side in new[] { Side.West, Side.East }) {
                    if (map.GetRoom(middle - InletPlacer.GetOutside(side)) is { } room) {
                        yield return new RadiatorPlace { Storey = storey, Room = room, Position = middle, Side = side };
                    }
                }
            }
        }

        // На дальней стене, если там пусто, иначе у ближней сбоку от двери, где её не видно
        private RadiatorPlace PlaceInStairwell(RoomPlan room) {
            HousePlan house = _network.House;
            WallSpace space = new(house);
            Vector2Int? seen = space.GetVisibleWalls(room).Where(w => space.IsFree(room, WallItemType.Radiator, w, 0)).OrderBy(w => w.x).Cast<Vector2Int?>().FirstOrDefault();
            if (seen is { } position) {
                WallItemPlan item = new() { Type = WallItemType.Radiator, Position = position };
                house.WallItems.Add(item);
                return new RadiatorPlace { Room = room, Position = position + Vector2Int.right * (Width / 2), Side = Side.North, Item = item };
            }

            int wall = room.Bounds.yMin - 1;
            return Enumerable.Range(room.Bounds.xMin, room.Bounds.width - Width + 1).Where(x => Enumerable.Range(x, Width).All(c => house.Walls.Contains(new Vector2Int(c, wall)))).OrderByDescending(x => x)
                .Select(x => new RadiatorPlace { Room = room, Position = new Vector2Int(x + Width / 2, wall), Side = Side.South }).FirstOrDefault();
        }

        // Спереди витрины, поэтому греют у глухих боковых стен
        private static IEnumerable<RadiatorPlace> FindInHall(RoomPlan hall) {
            foreach (Side side in new[] { Side.West, Side.East }) {
                foreach (int part in new[] { 1, 2 }) {
                    yield return new RadiatorPlace { Room = hall, Position = new Vector2Int(side == Side.West ? hall.Bounds.xMin - 1 : hall.Bounds.xMax, hall.Bounds.yMin + hall.Bounds.height * part / 3), Side = side };
                }
            }
        }
    }
}
