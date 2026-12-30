using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Переносит разводку из-под пола первого этажа в подвал: магистрали вдоль прохода, ветки к стоякам, вводы и выпуски.
    // Всё висит на стене прохода одно над другим, а в доме торцом, где эта стена боковая, рядом под потолком
    public class BasementNetworksPlanner {
        // Стояк подачи и обратки, холодной и горячей: в стороны от середины клетки
        public const float PairShift = 6f / 32f;
        private const float AroundSewer = 10f / 32f, AroundSewerCrowded = 8f / 32f;

        // Два толстых ввода рядом
        private const float InletShift = 10f / 32f;
        // Ввод, который упрётся во что-то сразу за стеной, хуже любого другого
        private const int Blocked = 1000, Around = 50, Detour = 5;
        private const float InletHeight = 3.25f, InletLead = 1.75f;

        // Из боковой стены подача и обратка выходят друг над другом. Нижняя поднимается дальше от стены, иначе её подъём пересёк бы верхнюю
        private const float UprightStep = 0.5f;

        public const float Ceiling = WallsView.FULL_WALL_HEIGHT;

        private readonly HousePlan _house, _basement;
        private readonly BasementAxes _axes;
        private readonly BasementRouter _router;
        private readonly BasementMain _power, _telecom, _feed, _return, _hot, _cold;

        // house — первый этаж. В погребе частного дома магистралей нет, и трубы там остаются под полом
        public static bool HasMains(HousePlan house) => house.Basement != null && house.Basement.Mains.size != Vector2Int.zero;

        public static void Plan(HousePlan house) {
            if (HasMains(house)) {
                new BasementNetworksPlanner(house).PlanAll();
            }
        }

        private BasementNetworksPlanner(HousePlan house) {
            _house = house;
            _basement = house.Basement;
            MoveRack();
            _axes = new BasementAxes(house);
            _router = new BasementRouter(_basement, _axes);
            _power = CreateMain(NetworkKind.LowVoltage, false, 172, 22);
            _telecom = CreateMain(NetworkKind.Telecom, false, 158, 36);
            _feed = CreateMain(NetworkKind.Heat, false, 138, 54);
            _return = CreateMain(NetworkKind.Heat, true, 118, 74);
            _hot = CreateMain(NetworkKind.HotWater, false, 102, 92);
            _cold = CreateMain(NetworkKind.ColdWater, false, 90, 108);
        }

        // height — на стене, aside — от неё, если трубы лежат рядом. Всё в точках
        private BasementMain CreateMain(NetworkKind kind, bool isReturn, int height, int aside) {
            const int above = 139, onWall = 6;
            BasementMain main = _axes.IsUpright ? new BasementMain(kind, isReturn, PipeThickness.Big, _axes.GetAcross(aside), above / 32f)
                : new BasementMain(kind, isReturn, PipeThickness.Big, _axes.GetAcross(onWall), height / 32f, true);
            RectInt mains = _basement.Mains;
            _router.Reserve(main, _axes.GetAlong(mains.min), _axes.GetAlong(mains.max));
            return main;
        }

        // Стояк опускается в стене перед комнатой и на экране закрыл бы высокий шкаф связи, а в стене за ним упёрся бы в его крышу: шкаф встаёт вдоль своей стены чуть в стороне
        private void MoveRack() {
            if (Find(FurnitureType.TelecomRack) is not { } rack || _basement.Rooms.Find(r => r.Cells.Contains(rack.Position)) is not { } room) {
                return;
            }

            int width = rack.Footprint.width, y = rack.Position.y, start = rack.Position.x;
            List<Vector2Int> risers = new[] { NetworkKind.Heat, NetworkKind.Sewer, NetworkKind.Telecom }.SelectMany(GetRisers).Concat(_house.Plumbing.Feeds.Select(f => f.Position))
                .Concat(_house.Wiring.Points.Where(p => p.Type is WirePointType.Riser or WirePointType.MainBoard).Select(p => p.Position)).Where(r => r.y <= y + 1 && r.y > y - Ceiling).ToList();
            HashSet<Vector2Int> taken = _basement.Furniture.Where(f => f != rack).SelectMany(f => f.Footprint.GetCells()).ToHashSet();
            bool IsFree(int x) => Enumerable.Range(x, width).Select(i => new Vector2Int(i, y)).All(c => room.Cells.Contains(c) && !taken.Contains(c) && !_basement.IsPassage(c + Vector2Int.up) && !_basement.IsPassage(c + Vector2Int.left) && !_basement.IsPassage(c + Vector2Int.right));
            // Стояки одной клетки расходятся в стороны почти на полклетки
            int CountRisers(int x) => risers.Count(r => r.x >= x - 1 && r.x <= x + width);
            // Кабели от шкафа поднимаются под потолок: на экране это поверх двери позади него
            bool IsBeforeDoor(int x) => _basement.Passages.Any(p => p.HasDoor && p.Area.width > p.Area.height && p.Area.yMin > y && p.Area.yMin < y + Ceiling && p.Area.xMin < x + width && p.Area.xMax > x);
            int place = Enumerable.Range(room.Bounds.xMin, room.Bounds.width).Where(x => x == start || IsFree(x)).OrderBy(IsBeforeDoor).ThenBy(CountRisers).ThenBy(x => Mathf.Abs(x - start)).First();
            rack.Position = new Vector2Int(place, y);
        }

        private void PlanAll() {
            ReserveRisers();
            // Трубы вдоль стен занимают место раньше, чем через них пойдут ветки
            BasementHeat heat = new(_axes, _router, _feed, _return, GetRisers(NetworkKind.Heat), GetHeatShift, Find(FurnitureType.HeatSubstation));
            BasementDrains drains = new(_house, _axes, _router);
            drains.LayAll();
            ConnectInlets(heat);
            heat.LayAll();
            foreach ((Vector2Int position, bool hasHot) in FromFar(_house.Plumbing.Feeds, f => f.Position)) {
                _router.AddBranch(_cold, new PipeStart(GetWaterTop(position, false), PipeEnd.Ceiling), PipeThickness.Thin);
                if (hasHot) {
                    _router.AddBranch(_hot, new PipeStart(GetWaterTop(position, true), PipeEnd.Ceiling), PipeThickness.Thin);
                }
            }

            foreach (WirePoint riser in FromFar(_house.Wiring.Points.Where(p => p.Type == WirePointType.Riser), p => p.Position)) {
                _router.AddBranch(_power, new PipeStart(_axes.ToAxes(riser.Position, Ceiling), PipeEnd.Ceiling), PipeThickness.Cable);
            }

            foreach (Vector2Int riser in FromFar(GetRisers(NetworkKind.Telecom), r => r)) {
                _router.AddBranch(_telecom, new PipeStart(_axes.ToAxes(riser, Ceiling), PipeEnd.Ceiling), PipeThickness.Cable);
            }

            _router.Settle();
            heat.Finish();
            drains.Finish();
            foreach (BasementMain main in new[] { _power, _telecom, _feed, _return, _hot, _cold }) {
                _router.Finish(main);
            }

            // До единственного стояка от щита одна клетка: кабель идёт к нему в перекрытии, а не петлёй под потолком
            if (!_router.Pipes.Contains(_power.Pipe)) {
                _power.Branches.ForEach(b => b.IsBuried = true);
            }

            LiftRackCable();

            new BasementEarth(_basement, _axes).AddAll(_router.Pipes);
            // Раньше ламп: те отойдут от сдвинутых труб
            BasementRows rows = BasementRows.Spread(_basement, BasementColumns.LeaveWalls(_basement));
            new BasementLampsPlacer(_basement).MoveHidden((area, depth) => _router.IsBehindPipes(area, depth) || rows.IsBehindMoved(area, depth));
            BasementRisers.LeaveDoors(_basement);
            BasementColumns.Spread(_basement);
            MoveNetworks();
        }

        // Стояки связи рядом со шкафом, без общей магистрали: кабель идёт из шкафа прямо в потолок, а к стоякам
        // расходится в перекрытии. Под потолком он свис бы петлёй перед дверцей
        private void LiftRackCable() {
            const float inSlab = 0.25f;
            if (Find(FurnitureType.TelecomRack) is not { } rack || _telecom.Branches.Count == 0 || _router.Pipes.Contains(_telecom.Pipe)) {
                return;
            }

            Vector3 output = _axes.ToAxes(BasementDevice.GetOutput(rack)), top = new(output.x, output.y, Ceiling), up = Vector3.forward * inSlab;
            foreach (BasementPipe cable in _telecom.Branches) {
                if (cable.Start != PipeEnd.Ceiling && cable.End != PipeEnd.Ceiling) {
                    _router.Remove(cable);
                    continue;
                }

                Vector3 riser = cable.Way[cable.Start == PipeEnd.Ceiling ? 0 : ^1];
                // Стояк уже сдвинут в перекрытии: до шкафа тянется тот же кусок
                BasementPipe shift = _router.Pipes.FirstOrDefault(p => p != cable && p.IsBuried && p.Kind == NetworkKind.Telecom && p.Way[^1] == riser);
                riser = shift?.Way[0] ?? riser;
                Vector3[] way = BasementRouter.Clean(new[] { riser, riser + up, new Vector3(top.x, riser.y, top.z) + up, top + up, top });
                BasementPipe hidden = shift ?? cable;
                (hidden.Way, hidden.Start, hidden.End, hidden.IsBuried) = (way, PipeEnd.Ceiling, PipeEnd.Ceiling, true);
                if (shift != null) {
                    _router.Remove(cable);
                }
            }

            _router.Add(new BasementPipe { Kind = NetworkKind.Telecom, Thickness = PipeThickness.Cable, Way = new[] { output, top }, Start = PipeEnd.Device, End = PipeEnd.Ceiling });
        }

        private void ReserveRisers() {
            // Кабель из шкафа связи может пойти прямо в потолок
            if (Find(FurnitureType.TelecomRack) is { } rack) {
                Vector3 output = _axes.ToAxes(BasementDevice.GetOutput(rack));
                _router.Block(new BasementPipe { Kind = NetworkKind.Telecom, Thickness = PipeThickness.Cable, Way = new[] { output, new Vector3(output.x, output.y, Ceiling) } });
            }

            foreach ((Vector2Int position, bool hasHot) in _house.Plumbing.Feeds) {
                _router.ReserveRiser(NetworkKind.ColdWater, false, PipeThickness.Thin, GetWaterTop(position, false));
                if (hasHot) {
                    _router.ReserveRiser(NetworkKind.HotWater, false, PipeThickness.Thin, GetWaterTop(position, true));
                }
            }

            GetRisers(NetworkKind.Sewer).ForEach(r => _router.ReserveRiser(NetworkKind.Sewer, false, PipeThickness.Middle, _axes.ToAxes(r, Ceiling)));
            GetRisers(NetworkKind.Telecom).ForEach(r => _router.ReserveRiser(NetworkKind.Telecom, false, PipeThickness.Cable, _axes.ToAxes(r, Ceiling)));
            foreach (WirePoint riser in _house.Wiring.Points.Where(p => p.Type == WirePointType.Riser)) {
                _router.ReserveRiser(NetworkKind.LowVoltage, false, PipeThickness.Cable, _axes.ToAxes(riser.Position, Ceiling));
            }
        }

        // Между холодной и горячей может стоять канализация
        private Vector3 GetWaterTop(Vector2Int riser, bool isHot) {
            float shift = !GetRisers(NetworkKind.Sewer).Contains(riser) ? PairShift : IsCrowded(riser) ? AroundSewerCrowded : AroundSewer;
            return _axes.ToAxes(riser, Ceiling) + GetAside(riser) * (isHot ? -shift : shift);
        }

        // Полотенцесушитель стоит на стояке рядом с водой и канализацией: пара труб отопления по сторонам от них
        private Vector3 GetHeatShift(Vector2Int riser) {
            const float aroundWater = 15f / 32f, aroundAll = 18f / 32f, crowded = 13f / 32f;
            bool hasSewer = GetRisers(NetworkKind.Sewer).Contains(riser), hasWater = _house.Plumbing.Feeds.Any(f => f.Position == riser);
            return GetAside(riser) * (hasWater && IsCrowded(riser) ? crowded : hasSewer && hasWater ? aroundAll : hasWater ? aroundWater : hasSewer ? AroundSewer : PairShift);
        }

        // В соседней клетке тоже стояки отопления: всем тесно
        private bool IsCrowded(Vector2Int riser) => GetRisers(NetworkKind.Heat).Any(r => (r - riser).sqrMagnitude == 1);

        // В какую сторону раздвигать стояки одной клетки: вдоль стены, в которой они стоят. У дома торцом
        // четыре трубы в боковой стене на экране встали бы столбиком, поэтому их раздвигают поперёк
        private Vector3 GetAside(Vector2Int riser) {
            bool isAcross = _axes.IsUpright && (_house.Plumbing.Feeds.Any(f => f.Position == riser) || _house.Walls.Contains(riser + Vector2Int.left) || _house.Walls.Contains(riser + Vector2Int.right));
            return isAcross ? Vector3.up : Vector3.right;
        }

        private List<Vector2Int> GetRisers(NetworkKind kind) => _house.Networks.Find(n => n.Kind == kind)?.Nodes.Where(n => n.Type == HouseNodeType.Riser).Select(n => n.Position).ToList() ?? new List<Vector2Int>();

        // Сначала дальние от магистралей: те, что ближе, подключатся к их веткам
        private IEnumerable<T> FromFar<T>(IEnumerable<T> items, System.Func<T, Vector2Int> getCell) {
            float wall = _axes.GetAcross(0);
            return items.OrderByDescending(i => Mathf.Abs(_axes.ToAxes(getCell(i), 0f).y - wall)).ThenBy(i => _axes.GetAlong(getCell(i))).ToList();
        }

        // Все вводы приходят к узлу в подвале, а ток — под свой щит
        private void ConnectInlets(BasementHeat heat) {
            // Газ в подвал не ведут: он идёт по фасаду
            _house.Inlets.RemoveAll(i => i.Kind is not (NetworkKind.Sewer or NetworkKind.Gas));
            FurniturePlan substation = Find(FurnitureType.HeatSubstation), meter = Find(FurnitureType.WaterMeterNode), pump = Find(FurnitureType.WaterPump), rack = Find(FurnitureType.TelecomRack);
            RectInt utility = _basement.Rooms.Find(r => r.Type == RoomType.BasementUtility)?.Bounds ?? _basement.Mains;
            Vector2Int place = Vector2Int.FloorToInt(utility.center);
            if (GetRisers(NetworkKind.Heat).Count > 0) {
                HouseInlet inlet = AddInlet(NetworkKind.Heat, substation?.Position + Vector2Int.one ?? place);
                PipeStart feed = GetStart(inlet, -InletShift, _axes.IsUpright ? UprightStep : 0f), back = GetStart(inlet, InletShift);
                if (substation != null) {
                    heat.Connect(substation, feed, back);
                } else {
                    _router.AddBranch(_feed, feed, PipeThickness.Big);
                    _router.AddBranch(_return, back, PipeThickness.Big);
                }
            }

            HouseInlet water = AddInlet(NetworkKind.ColdWater, meter?.Position ?? place);
            PipeStart cold = meter == null ? GetStart(water) : GetStart(water, BasementDevice.GetInput(meter));
            foreach (FurniturePlan device in new[] { meter, pump }.Where(d => d != null)) {
                _router.Connect(NetworkKind.ColdWater, false, PipeThickness.Big, cold, _axes.ToAxes(BasementDevice.GetInput(device)));
                cold = new PipeStart(_axes.ToAxes(BasementDevice.GetOutput(device)), PipeEnd.Device);
            }

            _router.AddBranch(_cold, cold, PipeThickness.Big);
            if (_house.Plumbing.Feeds.Any(f => f.HasHot)) {
                _router.AddBranch(_hot, GetStart(AddInlet(NetworkKind.HotWater, place)), PipeThickness.Big);
            }

            ConnectBoard();
            if (GetRisers(NetworkKind.Telecom).Count > 0) {
                HouseInlet inlet = AddInlet(NetworkKind.Telecom, rack?.Position ?? GetRisers(NetworkKind.Telecom)[0]);
                PipeStart cable = rack == null ? GetStart(inlet) : GetStart(inlet, BasementDevice.GetInput(rack));
                if (rack != null) {
                    _router.Connect(NetworkKind.Telecom, false, PipeThickness.Cable, cable, _axes.ToAxes(BasementDevice.GetInput(rack)));
                    cable = new PipeStart(_axes.ToAxes(BasementDevice.GetOutput(rack)), PipeEnd.Device);
                }

                _router.AddBranch(_telecom, cable, PipeThickness.Cable);
            }
        }

        // Кабель с улицы поднимается к вводному щиту первого этажа, а от щита спускается в лоток
        private void ConnectBoard() {
            const float input = 0.4375f, output = 0.75f;
            Vector2Int board = _house.Wiring.Points.Find(p => p.Type == WirePointType.MainBoard).Position;
            HouseInlet inlet = AddInlet(NetworkKind.LowVoltage, board);
            Vector3 wall = GetWall(inlet.Position), end = _axes.ToAxes(new Vector3(board.x + input, board.y, Ceiling)), start = _axes.ToAxes(new Vector3(board.x + output, board.y, Ceiling));
            ReserveCable(start);
            if (wall.y == end.y) {
                // Щит висит на той же стене: кабель поднимается к нему прямо в ней
                const float turn = 5f;
                Vector3[] way = BasementRouter.Clean(new[] { wall, new Vector3(wall.x, wall.y, turn), new Vector3(end.x, wall.y, turn), end });
                _router.Add(new BasementPipe { Kind = NetworkKind.LowVoltage, Thickness = PipeThickness.Cable, Way = way, Start = PipeEnd.Wall, End = PipeEnd.Ceiling, IsBuried = true });
            } else {
                ReserveCable(end);
                _router.Connect(NetworkKind.LowVoltage, false, PipeThickness.Cable, GetStart(inlet), _router.GetDrop(end), PipeEnd.Ceiling);
            }

            _router.AddBranch(_power, new PipeStart(start, PipeEnd.Ceiling), PipeThickness.Cable);
        }

        private void ReserveCable(Vector3 top) {
            _router.ReserveRiser(NetworkKind.LowVoltage, false, PipeThickness.Cable, top);
            _router.MoveRiser(top, false);
        }

        private HouseInlet AddInlet(NetworkKind kind, Vector2Int near) => Inlets.Add(_house, kind, Inlets.GetSide(_house), _axes.GetAlong(near), getPenalty: c => (_router.IsFree(GetWall(c), GetWall(c, InletLead)) ? 0 : Blocked) + CountHidden(c, near, kind) + (kind == NetworkKind.LowVoltage ? CountRisers(c, near) * Detour : 0));

        // Кабель к щиту идёт в толще стены, стояки отопления в ней же
        private int CountRisers(Vector2Int from, Vector2Int to) {
            float a = _axes.GetAlong(from), b = _axes.GetAlong(to), wall = GetWall(from).y;
            return GetRisers(NetworkKind.Heat).Count(r => Mathf.Abs(_axes.ToAxes(r, 0f).y - wall) < 1f && _axes.GetAlong(r) >= Mathf.Min(a, b) && _axes.GetAlong(r) <= Mathf.Max(a, b));
        }

        // Трубы пойдут мимо оборудования и дверей, а не перед ними. Двум толстым трубам рядом ещё и марш не обойти
        private float CountHidden(Vector2Int inlet, Vector2Int near, NetworkKind kind) {
            Vector3 from = GetWall(inlet, InletLead);
            from.z = BasementRouter.LowestAbove;
            Vector3 to = new(from.x, _axes.ToAxes(near, 0f).y, from.z);
            // Вдоль дома до прибора тоже не через шахту. Там труба идёт выше дверей
            const float aboveDoors = 0.75f;
            Vector3 turn = to + Vector3.forward * aboveDoors;
            float around = kind is NetworkKind.Heat or NetworkKind.ColdWater or NetworkKind.Telecom && _router.IsForbidden(turn, new Vector3(_axes.GetAlong(near), turn.y, turn.z)) ? Around : 0f;
            return around + new[] { -InletShift, InletShift }.Select(s => Vector3.right * s).Sum(s => _router.CountHidden(from + s, to + s) + (kind != NetworkKind.Heat || _router.IsFree(from + s, to + s) ? 0 : Detour));
        }

        // Труба выходит из наружной стены и поднимается под потолок, не задевая ту, что идёт вдоль этой стены. extra — на сколько дальше от неё
        private PipeStart GetStart(HouseInlet inlet, float shift = 0f, float extra = 0f) {
            const float toWall = 0.5f;
            return new PipeStart(GetWall(inlet.Position, InletLead + extra) + Vector3.right * shift, PipeEnd.Wall, GetWall(inlet.Position, toWall) + Vector3.right * shift);
        }

        // Точка на высоте ввода, на столько клеток внутрь дома от середины его стены
        private Vector3 GetWall(Vector2Int cell, float inside = 0f) {
            Vector3 wall = _axes.ToAxes(cell, InletHeight);
            return wall + Vector3.up * (_axes.GetInward(wall.y) * inside);
        }

        // Прямо напротив патрубка, если до него меньше клетки
        private PipeStart GetStart(HouseInlet inlet, Vector3 target) {
            float shift = _axes.ToAxes(target).x - _axes.GetAlong(inlet.Position);
            return GetStart(inlet, Mathf.Abs(shift) <= 1f ? shift : 0f);
        }

        private FurniturePlan Find(FurnitureType type) => _basement.Furniture.Find(f => f.Type == type);

        // Под полом первого этажа больше ничего нет, а вводы видно в подвале
        private void MoveNetworks() {
            foreach (HouseNetwork network in _house.Networks.Where(n => n.Kind != NetworkKind.Gas)) {
                network.Under.Clear();
                if (_house.Inlets.All(i => i.Kind != network.Kind)) {
                    continue;
                }

                network.Nodes.RemoveAll(n => n.Type == HouseNodeType.Inlet);
                HouseNetwork own = _basement.Networks.Find(n => n.Kind == network.Kind);
                if (own == null) {
                    _basement.Networks.Add(own = new HouseNetwork { Kind = network.Kind });
                }

                own.Nodes.AddRange(_house.Inlets.Where(i => i.Kind == network.Kind).Select(i => new HouseNode { Type = HouseNodeType.Inlet, Position = i.Position }));
                if (network.Kind == NetworkKind.Heat && Find(FurnitureType.HeatSubstation) is { } substation) {
                    own.Nodes.Add(new HouseNode { Type = HouseNodeType.HeatNode, Position = substation.Position, Device = substation, Height = BasementDevice.GetTop(substation) });
                }
            }

            _house.Wiring.Under.Clear();
            _house.Plumbing.ColdUnder.Clear();
            _house.Plumbing.HotUnder.Clear();
            _house.Plumbing.Points.RemoveAll(p => p.Type == PipePointType.Inlet);
            _basement.Plumbing = new PlumbingPlan();
        }
    }
}
