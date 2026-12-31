using System.Collections.Generic;
using System.Linq;
using LevelGeneration;
using UnityEngine;

namespace Survival {
    // Стены, окна, проёмы, перекрытия и лестницы района как пути тепла между комнатами. Считается один раз при загрузке
    public class ClimateLinksFinder {
        private const float WindowDraught = 0.35f, DoorDraught = 0.5f;

        private readonly ClimateConfig _config;
        private readonly IRoomService _rooms;
        private readonly Dictionary<Vector2Int, Room> _floor = new();
        private readonly Dictionary<(ClimateLinkKind kind, Room room, Room other), float> _touching = new();
        private readonly List<ClimateLink> _links = new();

        private ClimateLinksFinder(ClimateConfig config, IRoomService rooms) {
            _config = config;
            _rooms = rooms;
            foreach (Room room in rooms.Rooms) {
                foreach (Vector2Int cell in room.Cells) {
                    _floor[cell] = room;
                }
            }
        }

        public static List<ClimateLink> Find(ClimateConfig config, IRoomService rooms) {
            ClimateLinksFinder finder = new(config, rooms);
            foreach (PlacedHouse house in rooms.Rooms.Select(r => r.House).Distinct().ToList()) {
                finder.AddHouse(house);
            }

            finder.AddTouching();
            return finder._links;
        }

        private void AddHouse(PlacedHouse house) {
            int storey = 0;
            foreach (HousePlan plan in house.Plan.AllStoreys) {
                AddStorey(house, plan, storey++);
            }

            if (house.Plan.Basement != null) {
                AddStorey(house, house.Plan.Basement, Storeys.Basement);
            }
        }

        private void AddStorey(PlacedHouse house, HousePlan plan, int storey) {
            Vector2Int shift = house.Position + Vector2Int.up * (storey * Storeys.MapOffset);
            float thin = house.Plan.IsSheds || house.Plan.Scheme is HouseScheme.Garages ? _config.ThinWalls : 1f;
            Room outside = plan.IsBasement ? null : _rooms.Outdoors;
            foreach (Vector2Int wall in plan.Walls) {
                AddWall(plan, wall, shift, Vector2Int.left, outside, thin);
                AddWall(plan, wall, shift, Vector2Int.down, outside, thin);
            }

            foreach (WindowPlan window in plan.Windows) {
                AddWindow(new RectInt(window.Position, new Vector2Int(WindowPlan.Width, 1)), shift);
            }

            foreach (RectInt window in plan.SideWindows) {
                AddWindow(window, shift);
            }

            foreach (PassagePlan passage in plan.Passages) {
                AddPassage(passage, shift);
            }

            foreach (RoomPlan room in plan.Rooms) {
                AddFloor(plan, room, shift, storey);
            }

            foreach (StairsPlan stairs in plan.Stairs) {
                AddStairs(stairs, shift);
            }
        }

        private void AddWall(HousePlan plan, Vector2Int wall, Vector2Int shift, Vector2Int side, Room outside, float thin) {
            Room a = _floor.GetValueOrDefault(wall + side + shift), b = _floor.GetValueOrDefault(wall - side + shift);
            if (a == b) {
                return;
            }

            if (a != null && b != null) {
                Touch(ClimateLinkKind.Wall, a, b, _config.InnerWall);
                return;
            }

            // За стеной ещё одна стена или проём: здесь углы, и тепло там почти не уходит
            Vector2Int beyond = a == null ? wall + side : wall - side;
            if (!plan.IsInside(beyond)) {
                Touch(outside == null ? ClimateLinkKind.Ground : ClimateLinkKind.Wall, a ?? b, outside, outside == null ? _config.BasementGround : _config.OuterWall * thin);
            }
        }

        private void AddWindow(RectInt area, Vector2Int shift) {
            Room room = FindBeside(area, shift).FirstOrDefault(r => r != null);
            if (room == null) {
                return;
            }

            float heat = _config.Window * area.width * area.height;
            _links.Add(new ClimateLink { Kind = ClimateLinkKind.Window, Room = room, Other = _rooms.Outdoors, Heat = heat, Moisture = heat * WindowDraught, Cells = GetCells(area, shift) });
        }

        private void AddPassage(PassagePlan passage, Vector2Int shift) {
            List<Room> beside = FindBeside(passage.Area, shift);
            Room room = beside.FirstOrDefault(r => r != null), other = beside.FirstOrDefault(r => r != null && r != room) ?? _rooms.Outdoors;
            if (room == null) {
                return;
            }

            // Клетка глубокого проёма ничего не добавляет к его ширине
            int width = Mathf.Max(passage.Area.width, passage.Area.height);
            float open = width * (other.IsOutdoors ? _config.OuterOpening : _config.Opening);
            float closed = width * (passage.IsToBalcony ? _config.Window : _config.Door);
            _links.Add(new ClimateLink {
                Kind = passage.IsToBalcony ? ClimateLinkKind.Window : ClimateLinkKind.Passage, Room = room, Other = other,
                Heat = passage.IsToBalcony ? closed : open, Moisture = passage.IsToBalcony ? closed * WindowDraught : open,
                ClosedHeat = closed, ClosedMoisture = closed * DoorDraught, IsClosed = passage.HasDoor, Cells = GetCells(passage.Area, shift)
            });
        }

        // Комнаты по обе стороны стены: сначала поперёк экрана, потом вдоль
        private List<Room> FindBeside(RectInt area, Vector2Int shift) {
            Vector2Int middle = area.position + new Vector2Int(area.width / 2, area.height / 2) + shift;
            Vector2Int up = Vector2Int.up * area.height, right = Vector2Int.right * area.width;
            List<Room> vertical = new() { FindAlong(middle, Vector2Int.up, up), FindAlong(middle, Vector2Int.down, up) };
            List<Room> horizontal = new() { FindAlong(middle, Vector2Int.left, right), FindAlong(middle, Vector2Int.right, right) };
            bool isAcross = area.width > area.height || area.width == area.height && vertical.Count(r => r != null) >= horizontal.Count(r => r != null);
            (List<Room> main, List<Room> spare) = isAcross ? (vertical, horizontal) : (horizontal, vertical);
            return main.Any(r => r != null) ? main : spare;
        }

        private Room FindAlong(Vector2Int from, Vector2Int side, Vector2Int depth) {
            for (int i = 1; i <= Mathf.Max(depth.x, depth.y); i++) {
                if (_floor.TryGetValue(from + side * i, out Room room)) {
                    return room;
                }
            }

            return null;
        }

        private void AddFloor(HousePlan plan, RoomPlan roomPlan, Vector2Int shift, int storey) {
            Vector2Int up = Vector2Int.up * Storeys.MapOffset;
            Room room = _floor[roomPlan.Cells.First() + shift];
            foreach (Vector2Int cell in room.Cells) {
                if (_floor.TryGetValue(cell + up, out Room above)) {
                    Touch(ClimateLinkKind.Ceiling, room, above, _config.Ceiling);
                } else if (!plan.IsBasement && plan.Upper == null) {
                    Touch(ClimateLinkKind.Roof, room, _rooms.Outdoors, _config.Roof);
                }

                if (plan.IsBasement) {
                    Touch(ClimateLinkKind.Ground, room, null, _config.BasementGround);
                } else if (storey == 0 && !_floor.ContainsKey(cell - up)) {
                    Touch(ClimateLinkKind.Ground, room, null, _config.FirstFloor);
                }
            }

            if (room.Type == RoomType.Stairwell) {
                Touch(ClimateLinkKind.Ground, room, null, _config.StairwellMass * room.Cells.Count);
            }
        }

        private void AddStairs(StairsPlan stairs, Vector2Int shift) {
            Room bottom = _floor.GetValueOrDefault(stairs.Foot + shift), top = _floor.GetValueOrDefault(stairs.Top + shift + Vector2Int.up * Storeys.MapOffset);
            if (bottom == null || top == null) {
                return;
            }

            // Погреб закрыт люком
            float heat = stairs.IsLadder ? _config.Door * StairsPlan.LadderSize.x : _config.Stairs;
            _links.Add(new ClimateLink { Kind = ClimateLinkKind.Stairs, Room = bottom, Other = top, Heat = heat, Moisture = heat });
        }

        private void Touch(ClimateLinkKind kind, Room room, Room other, float heat) {
            // Порядок сторон не важен, но у одной пары он должен быть один
            if (other is { IsOutdoors: false } && other.Id < room.Id) {
                (room, other) = (other, room);
            }

            (ClimateLinkKind, Room, Room) key = (kind, room, other);
            _touching[key] = _touching.GetValueOrDefault(key) + heat;
        }

        private void AddTouching() {
            foreach (((ClimateLinkKind kind, Room room, Room other), float heat) in _touching) {
                _links.Add(new ClimateLink { Kind = kind, Room = room, Other = other, Heat = heat });
            }
        }

        private static List<Vector2Int> GetCells(RectInt area, Vector2Int shift) {
            List<Vector2Int> cells = new();
            foreach (Vector2Int cell in area.GetCells()) {
                cells.Add(cell + shift);
            }

            return cells;
        }
    }
}
