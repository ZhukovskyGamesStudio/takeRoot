using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Связь в доме с подъездами: оптика приходит в шкаф подвала, а без подвала в коробку каждого подъезда, поднимается слаботочным стояком,
    // на этаже маленькая коробка, от неё свой кабель в каждую квартиру к роутеру в прихожей, а от роутера к розеткам
    public class ApartmentTelecomPlanner {
        private const float CommonWallCost = 2f;

        private readonly HousePlan _house;
        private readonly List<StoreyParts> _parts;
        private readonly List<TelecomStorey> _storeys;

        // Шкаф провайдера в подвале, null — его нет
        private readonly FurniturePlan _rack;

        public ApartmentTelecomPlanner(HousePlan house) {
            _house = house;
            _parts = house.AllStoreys.Select(s => new StoreyParts(s)).ToList();
            _storeys = house.AllStoreys.Select(s => new TelecomStorey(s)).ToList();
            _rack = BuildingTelecomPlanner.GetRack(house);
        }

        public void PlanAll() {
            HouseNetwork inlet = _rack == null ? _storeys[0].AddPart(TelecomPart.Inlet) : null;
            List<HouseNetwork> trunks = _storeys.Select(s => s.AddPart(TelecomPart.Trunk)).ToList();
            List<List<HouseNode>> boxes = Enumerable.Range(0, _parts[0].Commons.Count).Select(s => PlanSection(s, trunks)).ToList();
            for (int i = 0; i < _storeys.Count; i++) {
                foreach (HousePart flat in _parts[i].Flats) {
                    ConnectFlat(_storeys[i], _parts[i].Commons[flat.Section], flat, boxes[flat.Section][i]);
                }
            }

            if (inlet != null) {
                LayUnderFloor(inlet, boxes.Select(b => b[0].Position).ToList());
            } else {
                BuildingTelecomPlanner.AddRackInlet(_house, _rack);
            }

            _storeys.ForEach(s => s.Finish());
        }

        // Стояк подъезда и коробка каждого этажа, снизу вверх
        private List<HouseNode> PlanSection(int section, List<HouseNetwork> trunks) {
            List<HousePart> commons = _parts.Select(p => p.Commons[section]).ToList();
            List<WallItemType> types = _storeys.Select((_, i) => i == 0 && _rack == null ? WallItemType.TelecomBox : WallItemType.FloorTelecomBox).ToList();
            List<List<BoardPlace>> places = commons.Select((c, i) => {
                WallSpace space = new(c.Plan);
                return c.Plan.Rooms.Where(r => r.Type != RoomType.LiftShaft).SelectMany(r => BoardPlaces.Find(c.Plan, space, r, types[i])).Where(p => !_storeys[i].Taken.Contains(p.Position)).ToList();
            }).ToList();
            BoardColumn column = BoardColumn.Pick(commons.Select(c => c.Plan).ToList(), commons[0].Plan.Walls, places, w => _storeys.Any(s => s.Taken.Contains(w)), _ => 0f);
            List<HouseNode> boxes = new();
            for (int i = 0; i < _storeys.Count; i++) {
                HouseNode box = _storeys[i].HangBox(types[i], column.Boards[i]);
                if (box.Item != null) {
                    // Квартирам этого подъезда тоже видно, что место занято
                    commons[i].Plan.WallItems.Add(box.Item);
                }

                BuildingTelecomPlanner.AddRiser(_storeys[i], trunks[i], box, column.Riser, i < _storeys.Count - 1, commons[i].IsOpen);
                boxes.Add(box);
            }

            return boxes;
        }

        private static void ConnectFlat(TelecomStorey storey, HousePart common, HousePart flat, HouseNode box) {
            Vector2 door = flat.Entrance.Area.center;
            bool hasInternet = flat.Flat < 0 || TelecomRouters.HasInternet(flat.Plan.Rooms[0].Household, flat.Flat);
            HouseNode router = hasInternet && TelecomRouters.FindPlace(flat.Plan, door, storey.Taken) is { } place ? TelecomRouters.Hang(flat.Plan, place, flat.Flat, storey.Taken) : null;
            flat.ReturnItems(storey.Plan);
            Func<Vector2Int, bool> isOpen = c => flat.IsOpen(c) || common.IsOpen(c);
            Func<Vector2Int, float> getCost = c => flat.IsOpen(c) ? 1f : CommonWallCost;
            if (router == null) {
                // Роутера нет: кабель идёт прямо к телевизору
                storey.Lay(TelecomPart.Line, flat.Flat, box, new[] { TelecomOutlets.Find(flat.Plan, flat.Flat, storey.Taken) }, isOpen, getCost);
                return;
            }

            HouseNetwork line = storey.Lay(TelecomPart.Line, flat.Flat, box, new[] { router }, isOpen, getCost);
            List<HouseNode> outlets = TelecomOutlets.FindAll(flat.Plan, flat.Flat, storey.Taken);
            if (outlets.Count > 0) {
                storey.Lay(TelecomPart.Rooms, flat.Flat, router, outlets, flat.IsOpen, _ => 1f, line);
            }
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
