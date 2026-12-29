using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Переносит разводку из-под пола первого этажа в подвал: магистрали вдоль прохода, ветки к стоякам, вводы и выпуски.
    // Всё висит на стене прохода одно над другим, а в доме торцом, где эта стена боковая, рядом под потолком
    public class BasementNetworksPlanner {
        // Стояк подачи и обратки, холодной и горячей: в стороны от середины клетки
        public const float PairShift = 6f / 32f;
        private const float AroundSewer = 8f / 32f;

        // Два толстых ввода рядом
        private const float InletShift = 10f / 32f;
        private const float InletHeight = 3.25f, InletLead = 1.75f;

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

        private void PlanAll() {
            ReserveRisers();
            // Трубы вдоль стен занимают место раньше, чем через них пойдут ветки
            BasementHeat heat = new(_axes, _router, _feed, _return, GetRisers(NetworkKind.Heat), _house.Plumbing.Feeds.Select(f => f.Position).Concat(GetRisers(NetworkKind.Sewer)), Find(FurnitureType.HeatSubstation));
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

            new BasementEarth(_basement, _axes).AddAll(_router.Pipes);
            MoveNetworks();
        }

        private void ReserveRisers() {
            foreach ((Vector2Int position, bool hasHot) in _house.Plumbing.Feeds) {
                _router.ReserveRiser(NetworkKind.ColdWater, PipeThickness.Thin, GetWaterTop(position, false));
                if (hasHot) {
                    _router.ReserveRiser(NetworkKind.HotWater, PipeThickness.Thin, GetWaterTop(position, true));
                }
            }

            GetRisers(NetworkKind.Sewer).ForEach(r => _router.ReserveRiser(NetworkKind.Sewer, PipeThickness.Middle, _axes.ToAxes(r, Ceiling)));
            GetRisers(NetworkKind.Telecom).ForEach(r => _router.ReserveRiser(NetworkKind.Telecom, PipeThickness.Cable, _axes.ToAxes(r, Ceiling)));
            foreach (WirePoint riser in _house.Wiring.Points.Where(p => p.Type == WirePointType.Riser)) {
                _router.ReserveRiser(NetworkKind.LowVoltage, PipeThickness.Cable, _axes.ToAxes(riser.Position, Ceiling));
            }
        }

        // Между холодной и горячей может стоять канализация
        private Vector3 GetWaterTop(Vector2Int riser, bool isHot) {
            float shift = GetRisers(NetworkKind.Sewer).Contains(riser) ? AroundSewer : PairShift;
            return _axes.ToAxes(riser, Ceiling) + Vector3.right * (isHot ? -shift : shift);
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
                PipeStart feed = GetStart(inlet, -InletShift), back = GetStart(inlet, InletShift);
                if (substation != null) {
                    heat.Connect(substation, _axes.IsUpright ? feed : GetStart(inlet, BasementDevice.GetInput(substation)), _axes.IsUpright ? back : GetStart(inlet, BasementDevice.GetInput(substation, 1)));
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
            Vector3 wall = GetWall(inlet.Position), end = _axes.ToAxes(new Vector3(board.x + input, board.y, Ceiling));
            if (wall.y == end.y) {
                // Щит висит на той же стене: кабель поднимается к нему прямо в ней
                const float turn = 5f;
                Vector3[] way = BasementRouter.Clean(new[] { wall, new Vector3(wall.x, wall.y, turn), new Vector3(end.x, wall.y, turn), end });
                _router.Add(new BasementPipe { Kind = NetworkKind.LowVoltage, Thickness = PipeThickness.Cable, Way = way, Start = PipeEnd.Wall, End = PipeEnd.Ceiling, IsBuried = true });
            } else {
                _router.Connect(NetworkKind.LowVoltage, false, PipeThickness.Cable, GetStart(inlet), end, PipeEnd.Ceiling);
            }

            _router.AddBranch(_power, new PipeStart(_axes.ToAxes(new Vector3(board.x + output, board.y, Ceiling)), PipeEnd.Ceiling), PipeThickness.Cable);
        }

        private HouseInlet AddInlet(NetworkKind kind, Vector2Int near) => Inlets.Add(_house, kind, Inlets.GetSide(_house), _axes.GetAlong(near), isFree: c => _router.IsFree(GetWall(c), GetWall(c, InletLead)));

        // Труба выходит из наружной стены и поднимается под потолок, не задевая ту, что идёт вдоль этой стены
        private PipeStart GetStart(HouseInlet inlet, float shift = 0f) {
            const float toWall = 0.5f;
            return new PipeStart(GetWall(inlet.Position, InletLead) + Vector3.right * shift, PipeEnd.Wall, GetWall(inlet.Position, toWall) + Vector3.right * shift);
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
