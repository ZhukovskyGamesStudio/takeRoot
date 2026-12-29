using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Связь там, где хозяин один: частный дом, магазин, тепловой пункт. Кабель с улицы идёт сразу к роутеру, а от него к розеткам
    public class SingleTelecomPlanner {
        private readonly HousePlan _house;
        private readonly List<TelecomStorey> _storeys;

        public SingleTelecomPlanner(HousePlan house) {
            _house = house;
            _storeys = house.AllStoreys.Select(s => new TelecomStorey(s)).ToList();
        }

        public void PlanAll() {
            TelecomStorey ground = _storeys[0];
            Vector2 door = _house.Passages.Find(p => p.IsEntrance)?.Area.center ?? _house.Size / 2;
            HouseNode router = HasInternet() && TelecomRouters.FindPlace(_house, door, ground.Taken) is { } place ? TelecomRouters.Hang(_house, place, 0, ground.Taken) : null;
            HouseNode end = router ?? TelecomOutlets.Find(_house, 0, ground.Taken);
            Side side = _house.IsPrivate ? BuildingPowerPlanner.GetStreetSide(_house) : Side.South;
            HouseInlet inlet = Inlets.Add(_house, NetworkKind.Telecom, side, end.Position.x);
            HouseNode start = new() { Type = HouseNodeType.Inlet, Position = inlet.Position };
            HouseNetwork feed = ground.Lay(TelecomPart.Inlet, 0, start, new[] { end }, IsOpen(_house), _ => 1f);
            feed.Nodes.Insert(0, start);
            if (router != null) {
                LayRooms(router, feed);
            }

            _storeys.ForEach(s => s.Finish());
        }

        private bool HasInternet() => _house.IsPrivate ? TelecomRouters.HasInternet(_house.Household, _house.Size.x + _house.Size.y) : _house.IsShop;

        private void LayRooms(HouseNode router, HouseNetwork feed) {
            List<List<HouseNode>> outlets = _storeys.Select(s => TelecomOutlets.FindAll(s.Plan, 0, s.Taken)).ToList();
            int last = outlets.FindLastIndex(o => o.Count > 0);
            if (last < 0) {
                return;
            }

            Vector2Int? riser = null;
            if (last > 0) {
                BoardPlace board = new(router.Position, 1, true, 0f);
                riser = BoardColumn.Pick(_storeys.Select(s => s.Plan).ToList(), _house.Walls, new[] { new List<BoardPlace> { board } }, w => feed.Lines.ContainsKey(w) || _storeys.Any(s => s.Taken.Contains(w)), _ => 0f).Riser;
            }

            for (int i = 0; i <= last; i++) {
                HouseNode source = i == 0 ? router : new HouseNode { Type = HouseNodeType.Riser, Position = riser!.Value };
                List<HouseNode> ends = outlets[i];
                if (i < last) {
                    ends.Add(new HouseNode { Type = HouseNodeType.Riser, Position = riser!.Value, Height = WiringPlan.RunHeight });
                }

                HouseNetwork part = _storeys[i].Lay(TelecomPart.Rooms, TelecomStorey.OwnFlat, source, ends, IsOpen(_storeys[i].Plan), _ => 1f, i == 0 ? feed : null);
                if (i > 0) {
                    part.Nodes.Add(source);
                }
            }
        }

        private static System.Func<Vector2Int, bool> IsOpen(HousePlan plan) => c => plan.Walls.Contains(c) || plan.IsPassage(c);
    }
}
