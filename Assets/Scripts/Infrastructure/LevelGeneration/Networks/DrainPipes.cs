using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Канализация, которую в квартире видно на глаз: стояк у стены и лежак над полом. Места те же, что у линий в линзе,
    // только труба стоит не в стене, а перед ней, со стороны приборов, которые в неё сливают
    public class DrainPipes {
        // Ось трубы от боковой стены, от дальней и от пола. От дальней дальше, чтобы на экране труба лежала ниже розеток: они начинаются в трёх пикселях над полом
        private const float FromWall = 0.5f + 5f / 32f, FromFarWall = 0.5f + 11f / 32f, FromFloor = 8f / 32f;

        private readonly HousePlan _plan;
        private readonly HouseNetwork _network;
        private readonly HashSet<RoomPlan> _wet;

        // Собраны заранее: на этаже девятиэтажки сотни комнат и предметов
        private readonly Dictionary<Vector2Int, RoomPlan> _rooms = new();
        private readonly HashSet<Vector2Int> _taken, _covered;
        private readonly ILookup<RoomPlan, Vector2Int> _drains;
        private readonly HashSet<Vector2Int> _riserCells;
        private readonly Dictionary<Vector2Int, FurnitureType> _devices = new();
        private readonly List<BasementPipe> _pipes = new();

        // Клетки стояков, которые видно, и где они стоят
        private readonly Dictionary<Vector2Int, Vector2> _risers = new();

        private DrainPipes(HousePlan plan, HouseNetwork network) {
            _plan = plan;
            _network = network;
            foreach (RoomPlan room in plan.Rooms) {
                foreach (Vector2Int cell in room.Cells) {
                    _rooms[cell] = room;
                }
            }

            _drains = network.Nodes.Where(n => n.Type == HouseNodeType.Drain && n.Device != null && GetRoom(n.Device.Footprint.position) != null).ToLookup(n => GetRoom(n.Device.Footprint.position), n => n.Position);
            _riserCells = network.Nodes.Where(n => n.Type == HouseNodeType.Riser).Select(n => n.Position).ToHashSet();
            foreach (FurniturePlan device in plan.Furniture.Where(f => f.Type is FurnitureType.Toilet or FurnitureType.Sink)) {
                foreach (Vector2Int cell in device.Footprint.GetCells()) {
                    _devices[cell] = device.Type;
                }
            }

            _wet = _drains.Select(g => g.Key).ToHashSet();
            _taken = plan.Furniture.SelectMany(f => f.Footprint.GetCells()).ToHashSet();
            _covered = plan.WallItems.SelectMany(i => Enumerable.Range(0, WallItemShapes.Get(i.Type).Width).Select(x => i.Position + Vector2Int.right * x)).ToHashSet();
        }

        public static List<BasementPipe> Find(HousePlan plan) {
            HouseNetwork network = plan.Networks.Find(n => n.Kind == NetworkKind.Sewer);
            if (network == null || plan.IsBasement) {
                return new List<BasementPipe>();
            }

            DrainPipes drains = new(plan, network);
            foreach (HouseNode riser in network.Nodes.Where(n => n.Type == HouseNodeType.Riser)) {
                drains.AddRiser(riser.Position);
            }

            drains.AddLevelRuns();
            drains.AddDeepRuns();
            return drains._pipes;
        }

        private void AddRiser(Vector2Int cell) {
            if (FindPlace(cell) is not { } place) {
                return;
            }

            _risers[cell] = place;
            _pipes.Add(new BasementPipe { Kind = NetworkKind.Sewer, Thickness = PipeThickness.Middle, Way = new[] { new Vector3(place.x, place.y, 0f), new Vector3(place.x, place.y, Storeys.Height) }, Start = PipeEnd.Floor, End = PipeEnd.Ceiling });
        }

        // Где стоит стояк. null, если его не видно или он пришёлся бы на дверь, окно или шкафчик
        private Vector2? FindPlace(Vector2Int cell) {
            if (IsWet(cell + Vector2Int.down)) {
                return IsFree(cell) ? new Vector2(cell.x, cell.y - FromFarWall) : null;
            }

            foreach (Vector2Int side in GetSides(cell).Where(s => IsWet(cell + s))) {
                RoomPlan room = GetRoom(cell + side);
                // На своём ряду может стоять ванна, тогда стояк чуть в стороне
                foreach (int shift in new[] { 0, 1, -1, 2, -2 }) {
                    Vector2Int floor = cell + side + Vector2Int.up * shift;
                    bool isAtDoor = _plan.IsPassage(floor + Vector2Int.up) || _plan.IsPassage(floor + Vector2Int.down) || _plan.IsPassage(floor - side);
                    if (GetRoom(floor) != room || isAtDoor || !IsFree(FindWallBehind(floor))) {
                        continue;
                    }

                    // За унитазом или раковиной у этой же стены
                    bool isTaken = _taken.Contains(floor);
                    if (!isTaken || !_taken.Contains(floor + Vector2Int.up)) {
                        const float behind = 0.45f;
                        return new Vector2(cell.x + side.x * FromWall, isTaken ? floor.y + behind : floor.y);
                    }
                }
            }

            return null;
        }

        // Стена, на фоне которой видно стояк, стоящий у боковой
        private Vector2Int FindWallBehind(Vector2Int floor) {
            Vector2Int wall = floor;
            while (GetRoom(wall) != null) {
                wall += Vector2Int.up;
            }

            return wall;
        }

        private bool IsFree(Vector2Int wall) {
            return _plan.Walls.Contains(wall) && !_covered.Contains(wall) && !_plan.IsUnderWindow(wall);
        }

        // Вдоль дальней стены комнаты
        private void AddLevelRuns() {
            foreach (Vector2Int start in _network.Lines.Keys.Where(c => IsLevel(c) && !IsLinked(c + Vector2Int.left, c))) {
                Vector2Int end = start;
                while (IsLinked(end, end + Vector2Int.right)) {
                    end += Vector2Int.right;
                }

                float y = start.y - FromFarWall;
                AddRun(Enumerable.Range(0, end.x - start.x + 1).Select(i => start + Vector2Int.right * i).ToList(), Vector2Int.down, c => new Vector2(c.x, y), GetLevelEnd(start, Vector2Int.left, y), GetLevelEnd(end, Vector2Int.right, y));
            }

            bool IsLinked(Vector2Int left, Vector2Int right) => IsLevel(left) && IsLevel(right) && Has(left, WireSides.Right);
        }

        private bool IsLevel(Vector2Int cell) => _network.Lines.ContainsKey(cell) && _plan.Walls.Contains(cell) && IsWet(cell + Vector2Int.down);

        // Линия уходит в угол: там труба поворачивает вдоль боковой стены или проходит сквозь неё
        private (Vector2 Point, PipeEnd End) GetLevelEnd(Vector2Int cell, Vector2Int side, float y) {
            if (!Has(cell, side.x < 0 ? WireSides.Left : WireSides.Right)) {
                return (new Vector2(cell.x, y), PipeEnd.Joint);
            }

            Vector2Int corner = cell + side;
            if (!_plan.Walls.Contains(corner)) {
                // Под дверью труба идёт в полу
                return (new Vector2(cell.x, y), PipeEnd.Floor);
            }

            bool isTurning = Has(corner, WireSides.Down) && GetDeepSide(corner + Vector2Int.down) == -side;
            return isTurning ? (new Vector2(corner.x - side.x * FromWall, y), PipeEnd.Joint) : (new Vector2(corner.x - side.x * 0.5f, y), PipeEnd.Wall);
        }

        // Вдоль боковых стен
        private void AddDeepRuns() {
            // Под дверью труба в полу, и чашка не должна лежать на пороге. В единственном ряду отступать некуда: там ближняя стена
            // У ближней стены она уходит в пол, не доходя до её среза
            const float underDoor = 0.5f, atWall = 0.5f - 8f / 32f;
            foreach (Vector2Int start in _network.Lines.Keys.Where(c => GetDeepSide(c) != null && !IsLinked(c + Vector2Int.down, c))) {
                Vector2Int side = GetDeepSide(start).Value, end = start;
                while (IsLinked(end, end + Vector2Int.up)) {
                    end += Vector2Int.up;
                }

                List<Vector2Int> cells = Enumerable.Range(0, end.y - start.y + 1).Select(i => start + Vector2Int.up * i).ToList();
                float x = start.x + side.x * FromWall;
                Vector2Int above = end + Vector2Int.up;
                bool isTurning = Has(end, WireSides.Up) && Has(above, side.x > 0 ? WireSides.Right : WireSides.Left) && IsLevel(above + side);
                // Посреди комнаты линия сворачивает к соседям внутри боковой стены: гильза стены там висела бы в воздухе
                (Vector2, PipeEnd) far = isTurning ? (new Vector2(x, above.y - FromFarWall), PipeEnd.Joint) : Has(end, WireSides.Up) ? _plan.IsPassage(above) || !_plan.Walls.Contains(above + side) ? (new Vector2(x, start == end ? end.y : end.y - underDoor), PipeEnd.Floor) : (new Vector2(x, end.y + 0.5f), PipeEnd.Wall) : (new Vector2(x, end.y), PipeEnd.Joint);
                (Vector2, PipeEnd) near = !Has(start, WireSides.Down) ? (new Vector2(x, start.y), PipeEnd.Joint) : _plan.IsPassage(start + Vector2Int.down) || !_plan.Walls.Contains(start + Vector2Int.down + side) ? (new Vector2(x, start.y), PipeEnd.Floor) : (new Vector2(x, start.y - atWall), PipeEnd.Floor);
                bool isOuter = GetRoom(start + Vector2Int.down * 2 + side) == null && GetRoom(start + Vector2Int.down * 2) == null;
                bool hasRiser = cells.Any(_risers.ContainsKey), isNearOut = near.Item2 != PipeEnd.Joint, isFarOut = far.Item2 != PipeEnd.Joint;
                List<Vector2Int> devices = cells.Where(c => _devices.ContainsKey(c + side)).ToList();
                if (devices.Count == 0 && !hasRiser && isNearOut && isFarOut) {
                    // Чужая труба проходит мимо, ни один прибор в неё не сливает: она остаётся в стене
                    continue;
                }

                // Сток у прибора один. Второй конец приносит воду из другой комнаты, и на глаз это второй сток
                bool isNearExtra = devices.Count > 0 && isNearOut && (hasRiser || isFarOut && (isOuter || !IsToRiser(start, Vector2Int.down, cells)));
                // Стояк за дальним углом, а ближе к зрителю сливать нечему: труба начинается у последнего прибора
                isNearExtra |= devices.Count > 0 && isNearOut && isTurning && IsToRiser(end, Vector2Int.up, cells) && !IsToDevice(cells, devices[0], side);
                bool isFarExtra = devices.Count > 0 && isFarOut && (hasRiser || isNearOut && !isNearExtra);
                if (isNearExtra) {
                    int low = cells.First(c => devices.Contains(c) || _risers.ContainsKey(c)).y;
                    near = (new Vector2(x, low), PipeEnd.Joint);
                    cells.RemoveAll(c => c.y < low);
                }

                if (isFarExtra) {
                    int high = cells.Last(c => devices.Contains(c) || _risers.ContainsKey(c)).y;
                    far = (new Vector2(x, high), PipeEnd.Joint);
                    cells.RemoveAll(c => c.y > high);
                }

                AddRun(cells, side, c => new Vector2(x, c.y), HideUnderDevice(near, cells[0] + side), HideUnderDevice(far, cells[^1] + side));
            }

            bool IsLinked(Vector2Int below, Vector2Int above) => GetDeepSide(below) is { } side && GetDeepSide(above) == side && Has(below, WireSides.Up);
        }

        // Открытый конец прячется за баком унитаза или чашей раковины, а не торчит муфтой рядом
        private (Vector2, PipeEnd) HideUnderDevice((Vector2 Point, PipeEnd End) end, Vector2Int cell) {
            const float tank = 0.35f, basin = 1.05f;
            // На углу и у стояка труба не кончается, а раковина в дальнем ряду уже у самой стены
            bool isOpen = end.End == PipeEnd.Joint && Mathf.Abs(end.Point.y - cell.y) < 0.01f && !_risers.Values.Any(r => Mathf.Abs(r.x - end.Point.x) < 0.01f && Mathf.Abs(r.y - cell.y) < 1.5f);
            float up = !isOpen || !_devices.TryGetValue(cell, out FurnitureType type) ? 0f : type == FurnitureType.Sink && GetRoom(cell + Vector2Int.up) != null ? basin : tank;
            return (end.Point + Vector2.up * up, end.End);
        }

        // Есть ли стояк с той стороны, куда линия уходит из клетки from
        private bool IsToRiser(Vector2Int from, Vector2Int step, List<Vector2Int> run) => GetLine(from, step, run).Any(_riserCells.Contains);

        // Сливает ли в трубу ближе к зрителю, чем device, другой прибор той же квартиры. Сток самого device бывает и там, за углом
        private bool IsToDevice(List<Vector2Int> run, Vector2Int device, Vector2Int side) {
            HashSet<Vector2Int> line = GetLine(device, Vector2Int.down, run.Where(c => c.y >= device.y).ToList()).ToHashSet();
            int flat = GetRoom(device + side).Flat;
            return _network.Nodes.Any(n => n.Type == HouseNodeType.Drain && n.Device != null && line.Contains(n.Position) && !n.Device.Footprint.Contains(device + side) && GetRoom(n.Device.Footprint.position)?.Flat == flat);
        }

        // Клетки линии с той стороны, куда она уходит из клетки from
        private IEnumerable<Vector2Int> GetLine(Vector2Int from, Vector2Int step, List<Vector2Int> run) {
            HashSet<Vector2Int> seen = new(run) { from + step };
            Queue<Vector2Int> queue = new(new[] { from + step });
            while (queue.Count > 0) {
                Vector2Int cell = queue.Dequeue();
                yield return cell;
                foreach ((WireSides side, Vector2Int shift) in new[] { (WireSides.Up, Vector2Int.up), (WireSides.Down, Vector2Int.down), (WireSides.Left, Vector2Int.left), (WireSides.Right, Vector2Int.right) }) {
                    if (Has(cell, side) && seen.Add(cell + shift)) {
                        queue.Enqueue(cell + shift);
                    }
                }
            }
        }

        // С какой стороны боковой стены идёт труба. null — не идёт
        private Vector2Int? GetDeepSide(Vector2Int cell) {
            if (!_network.Lines.ContainsKey(cell) || !_plan.Walls.Contains(cell) || (_network.Lines[cell] & (WireSides.Up | WireSides.Down)) == 0) {
                return null;
            }

            foreach (Vector2Int side in GetSides(cell)) {
                if (IsWet(cell + side)) {
                    return side;
                }
            }

            return null;
        }

        // Сначала сторона, где стоят приборы: за общей стеной бывает чужой санузел
        private IEnumerable<Vector2Int> GetSides(Vector2Int cell) {
            int GetDistance(Vector2Int side) => _drains[GetRoom(cell + side)].Select(d => (d - cell).sqrMagnitude).DefaultIfEmpty(int.MaxValue).Min();
            return new[] { Vector2Int.right, Vector2Int.left }.OrderBy(GetDistance);
        }

        // У стояка труба делится: каждая половина входит в него со своей стороны
        private void AddRun(List<Vector2Int> cells, Vector2Int front, System.Func<Vector2Int, Vector2> getPoint, (Vector2 Point, PipeEnd End) start, (Vector2 Point, PipeEnd End) end) {
            // В комнате с унитазом вся труба толстая: на углу она одна и та же
            bool hasToilet = GetRoom(cells[0] + front) is { } room && _plan.Furniture.Any(f => f.Type == FurnitureType.Toilet && room.Cells.Contains(f.Footprint.position));
            foreach (Vector2Int cell in cells.Where(_risers.ContainsKey)) {
                Vector2 riser = _risers[cell], axis = getPoint(cell);
                // Стояк может стоять у другой стены того же угла
                if (Mathf.Abs(front.x != 0 ? riser.x - axis.x : riser.y - axis.y) < 0.01f) {
                    Add(start, (riser, PipeEnd.Joint), hasToilet);
                    if (Vector2.Dot(end.Point - riser, end.Point - start.Point) <= 0f) {
                        // Стояк сдвинут за конец трубы
                        return;
                    }

                    start = (riser, PipeEnd.Joint);
                }
            }

            Add(start, end, hasToilet);
        }

        private void Add((Vector2 Point, PipeEnd End) start, (Vector2 Point, PipeEnd End) end, bool isThick) {
            const float shortest = 0.4f;
            if ((end.Point - start.Point).magnitude < shortest) {
                return;
            }

            List<Vector3> way = new() { ToWay(start.Point), ToWay(end.Point) };
            if (start.End == PipeEnd.Floor) {
                way.Insert(0, start.Point);
            }

            if (end.End == PipeEnd.Floor) {
                way.Add(end.Point);
            }

            _pipes.Add(new BasementPipe { Kind = NetworkKind.Sewer, Thickness = isThick ? PipeThickness.Middle : PipeThickness.Thin, Way = way.ToArray(), Start = start.End, End = end.End });
        }

        private static Vector3 ToWay(Vector2 point) => new(point.x, point.y, FromFloor);

        private bool Has(Vector2Int cell, WireSides side) => (_network.Lines.GetValueOrDefault(cell) & side) != 0;
        private RoomPlan GetRoom(Vector2Int cell) => _rooms.GetValueOrDefault(cell);
        private bool IsWet(Vector2Int cell) => GetRoom(cell) is { } room && _wet.Contains(room);
    }
}
