using System.Collections.Generic;
using System.Linq;
using LevelGeneration;
using UnityEngine;

namespace Survival {
    // Где завелись аномалии. Жарка и студень чаще в домах: там их можно приспособить под тепло или холод
    public class AnomalyPlacer {
        private const int Tries = 3000, OpenTries = 2500, RugMargin = 2, YardTries = 5000, StrictYardTries = 3500, OpenWidth = 7, CrownHeight = 9, ClearWidth = 3, WallCover = 3, RoomyCells = 20, MinPlaces = 4;

        private readonly AnomalyConfig _config;
        private readonly DistrictPlan _plan;
        private readonly IRoomService _rooms;
        private readonly GiantMap _map;
        private readonly IGridService _grid;
        private readonly List<Room> _lairs;
        private readonly List<Anomaly> _placed = new();

        public AnomalyPlacer(AnomalyConfig config, DistrictPlan plan, IRoomService rooms, GiantMap map, IGridService grid, List<Room> lairs) {
            _config = config;
            _plan = plan;
            _rooms = rooms;
            _map = map;
            _grid = grid;
            _lairs = lairs;
        }

        // Все четыре вида есть всегда, остальные — как повезёт
        public List<Anomaly> Place() {
            int count = Random.Range(_config.Count.x, _config.Count.y + 1);
            for (int i = 0; i < count; i++) {
                AnomalyType type = (AnomalyType)(i < 4 ? i : Random.Range(0, 4));
                bool isIndoors = type is AnomalyType.Scorcher or AnomalyType.Jelly && i < 4;
                if ((isIndoors ? FindInRoom(type) : FindOutdoors()) is { } center) {
                    _placed.Add(new Anomaly { Type = type, Center = center, Radius = Random.Range(_config.Radius.x, _config.Radius.y) });
                }
            }

            return _placed;
        }

        private Vector2Int? FindInRoom(AnomalyType type) {
            List<Room> rooms = _rooms.Rooms.Where(r => r.House != _plan.StartHouse && !IsLair(r.House) && r.Cells.Count >= RoomyCells && r.Storey <= 0 && r.Type is not (RoomType.Stairwell or RoomType.Bathroom))
                .Where(r => type == AnomalyType.Jelly == r.Storey < 0).ToList();
            if (rooms.Count == 0) {
                rooms = _rooms.Rooms.Where(r => r.House != _plan.StartHouse && !IsLair(r.House) && r.Cells.Count >= RoomyCells && r.Storey == 0 && r.Type != RoomType.Stairwell).ToList();
            }

            for (int i = 0; i < Tries && rooms.Count > 0; i++) {
                Room room = rooms[Random.Range(0, rooms.Count)];
                Vector2Int cell = room.Cells.ElementAt(Random.Range(0, room.Cells.Count));
                if (!_grid.IsOccupiedPos(cell.x, cell.y) && IsWhole(cell, room.Cells.Contains) && HasPlaceNear(cell, room) && IsApart(cell) && (i > OpenTries || IsClearFloor(cell, room) && !IsUnderRug(cell, room))) {
                    return cell;
                }
            }

            return null;
        }

        private bool IsLair(PlacedHouse house) => _lairs.Any(l => l.House == house);

        private Vector2Int? FindOutdoors() {
            RectInt area = _plan.Area;
            for (int i = 0; i < YardTries; i++) {
                Vector2Int cell = new(Random.Range(area.xMin + 4, area.xMax - 4), Random.Range(area.yMin + 4, area.yMax - 4));
                if (!_map.IsTight(cell) && IsWhole(cell, c => _rooms.Get(c).IsOutdoors) && !_plan.RoadCells.Contains(cell) && !IsBehindHouse(cell) && !IsUnderTree(cell) && IsApart(cell) && (i > StrictYardTries ? IsInTheOpen(cell, ClearWidth, ClearWidth) : IsOnLawn(cell) && IsInTheOpen(cell, OpenWidth, CrownHeight))) {
                    return cell;
                }
            }

            return null;
        }

        // Не под столом, не за шкафом и не за окном ближней стены: всё это рисуется поверх четырёх клеток за собой
        private bool IsClearFloor(Vector2Int center, Room room) {
            for (int x = -2; x <= 2; x++) {
                for (int y = -WallCover; y <= 1; y++) {
                    Vector2Int cell = center + new Vector2Int(x, y);
                    if (!room.Cells.Contains(cell) || _grid.IsOccupiedPos(cell.x, cell.y)) {
                        return false;
                    }
                }
            }

            return true;
        }

        // Ковёр рисуется поверх пола и спрятал бы её почти целиком
        private static bool IsUnderRug(Vector2Int center, Room room) {
            return room.Storey == 0 && room.House != null && room.House.Plan.Furniture.Where(f => FurnitureShapes.IsFlat(f.Type)).Any(f => {
                RectInt rug = f.Footprint;
                Vector2Int margin = Vector2Int.one * RugMargin;
                return new RectInt(rug.position + room.House.Position - margin, rug.size + margin * 2).Contains(center);
            });
        }

        // Крона дерева и стена дома, стоящие ближе к камере, закрыли бы её, а забор разрезал бы пополам
        private bool IsInTheOpen(Vector2Int center, int width, int below) {
            for (int x = -width; x <= width; x++) {
                for (int y = -below; y <= ClearWidth; y++) {
                    Vector2Int cell = center + new Vector2Int(x, y);
                    if (_grid.IsOccupiedPos(cell.x, cell.y) || !_rooms.Get(cell).IsOutdoors) {
                        return false;
                    }
                }
            }

            return true;
        }

        // За многоэтажкой двор закрыт её стеной и крышей: там аномалию не увидеть
        private bool IsBehindHouse(Vector2Int center) {
            Vector2Int margin = Vector2Int.one * ClearWidth;
            return _plan.Houses.Any(h => new RectInt(h.Drawn.position - margin, h.Drawn.size + margin * 2).Contains(center));
        }

        // Крона шире ствола и выше его: занятых клеток под ней нет, а землю она закрывает
        private bool IsUnderTree(Vector2Int center) {
            RectInt place = GetPlace(center);
            return _plan.Objects.Any(o => o.Type is FurnitureType.RegularTree or FurnitureType.Birch or FurnitureType.YoungTree && TreePlanner.GetCrown(o.Type, o.View, o.Position).Overlaps(place));
        }

        // Комья и опалины читаются на траве, а не на плитке
        private bool IsOnLawn(Vector2Int center) {
            RectInt place = GetPlace(center);
            return !_plan.Surfaces.Concat(_plan.Lots).Any(s => s.Overlaps(place)) && !place.GetCells().Any(c => _plan.Paths.Contains(c) || _plan.ApronCells.Contains(c) || _plan.RoadCells.Contains(c));
        }

        private static RectInt GetPlace(Vector2Int center) => new(center - Vector2Int.one * ClearWidth, Vector2Int.one * (ClearWidth * 2 + 1));

        // Не лежит на стене и не вылезает из-под крыши
        private static bool IsWhole(Vector2Int center, System.Func<Vector2Int, bool> isInside) {
            return isInside(center + Vector2Int.left * 2) && isInside(center + Vector2Int.right * 2) && isInside(center + Vector2Int.up * 2) && isInside(center + Vector2Int.down * 2);
        }

        // К ней можно подойти и встать рядом, не наступая
        private bool HasPlaceNear(Vector2Int center, Room room) {
            return room.Cells.Count(c => Vector2Int.Distance(c, center) is > 3f and < 6f && !_grid.IsOccupiedPos(c.x, c.y)) >= MinPlaces;
        }

        private bool IsApart(Vector2Int cell) {
            Vector2Int ground = new(cell.x, Storeys.GetGroundY(cell.y));
            bool isFarFromStart = _plan.StartHouse == null || Vector2.Distance(ground, _plan.StartHouse.Area.center) >= _config.StartDistance;
            bool isFarFromLairs = _lairs.All(l => Vector2.Distance(ground, l.House.Area.center) >= _config.StartDistance);
            return isFarFromStart && isFarFromLairs && _placed.All(a => Vector2.Distance(ground, new Vector2Int(a.Center.x, Storeys.GetGroundY(a.Center.y))) >= _config.Gap);
        }
    }
}
