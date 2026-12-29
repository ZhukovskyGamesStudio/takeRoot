using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Связь в доме с подъездами: в каждом подъезде на первом этаже коробка, от неё слаботочный стояк, на этаже кабель в каждую квартиру
    public class ApartmentTelecomPlanner {
        private const float CommonWallCost = 2f;

        private readonly HousePlan _house;
        private readonly List<StoreyParts> _storeys;

        public ApartmentTelecomPlanner(HousePlan house) {
            _house = house;
            _storeys = house.AllStoreys.Select(s => new StoreyParts(s)).ToList();
        }

        public void PlanAll() {
            List<HouseNetwork> networks = _storeys.Select(s => TelecomOutlets.AddNetwork(s.Plan)).ToList();
            List<HashSet<Vector2Int>> taken = _storeys.Select(s => TelecomOutlets.GetTaken(s.Plan)).ToList();
            List<Vector2Int> boxes = new(), risers = new();
            for (int section = 0; section < _storeys[0].Commons.Count; section++) {
                BoardColumn column = PlanSection(section, networks, taken);
                boxes.Add(column.Boards[0].Position);
                risers.Add(column.Riser);
            }

            for (int i = 0; i < _storeys.Count; i++) {
                foreach (HousePart flat in _storeys[i].Flats) {
                    ConnectFlat(networks[i], _storeys[i].Commons[flat.Section], flat, risers[flat.Section], taken[i]);
                }
            }

            LayUnderFloor(networks[0], boxes);
        }

        private BoardColumn PlanSection(int section, List<HouseNetwork> networks, List<HashSet<Vector2Int>> taken) {
            HousePart common = _storeys[0].Commons[section];
            List<BoardPlace> places = common.Plan.Rooms.Where(r => r.Type != RoomType.LiftShaft).SelectMany(r => BoardPlaces.Find(common.Plan, new WallSpace(common.Plan), r, WallItemType.TelecomBox)).Where(p => !taken[0].Contains(p.Position)).ToList();
            BoardColumn column = BoardColumn.Pick(_storeys.Select(s => s.Commons[section].Plan).ToList(), common.Plan.Walls, new[] { places }, w => taken.Any(t => t.Contains(w)), _ => 0f);
            BoardPlace box = column.Boards[0];
            WallItemPlan item = null;
            if (box.IsSeen) {
                item = new WallItemPlan { Type = WallItemType.TelecomBox, Position = box.Position };
                _house.WallItems.Add(item);
            }

            networks[0].Nodes.Add(new HouseNode { Type = HouseNodeType.TelecomBox, Position = box.Position, Height = RoomWiring.GetMiddle(WallItemType.TelecomBox), Item = item });
            new WallRouter(common.IsOpen, networks[0].Lines, box.Position, _ => 1f).Lay(column.Riser);
            for (int i = 0; i < _storeys.Count; i++) {
                networks[i].Nodes.Add(new HouseNode { Type = HouseNodeType.Riser, Position = column.Riser, Height = i < _storeys.Count - 1 ? WiringPlan.RunHeight : 0f });
                networks[i].Lines.TryAdd(column.Riser, WireSides.None);
                taken[i].Add(column.Riser);
            }

            return column;
        }

        private static void ConnectFlat(HouseNetwork network, HousePart common, HousePart flat, Vector2Int riser, HashSet<Vector2Int> taken) {
            HouseNode outlet = TelecomOutlets.Find(flat.Plan, flat.Flat, taken);
            Dictionary<Vector2Int, WireSides> lines = new();
            new WallRouter(c => flat.IsOpen(c) || common.IsOpen(c), lines, riser, c => flat.IsOpen(c) ? 1f : CommonWallCost).Lay(outlet.Position);
            network.Nodes.Add(outlet);
            network.Lines.Merge(lines);
        }

        private void LayUnderFloor(HouseNetwork network, List<Vector2Int> boxes) {
            Vector2Int first = boxes[0];
            int along = StoreyParts.GetAlong(_house, first);
            HouseInlet inlet = Inlets.Add(_house, NetworkKind.Telecom, Inlets.GetSide(_house), along, along);
            network.Nodes.Add(new HouseNode { Type = HouseNodeType.Inlet, Position = inlet.Position });
            UnderFloor.LayComb(network.Under, _house.IsEndOn, _house.IsEndOn ? first.x : first.y, boxes.Append(inlet.Position).ToList());
        }
    }
}
