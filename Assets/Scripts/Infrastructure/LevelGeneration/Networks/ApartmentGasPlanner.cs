using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Газ в доме с квартирами. Труба выходит из земли у левого угла фасада, поднимается до пола второго этажа и там обходит дом снаружи,
    // как она и нарисована. От неё через кухни вверх и вниз идут стояки
    public class ApartmentGasPlanner {
        private const float BadPlace = 30f;
        private const int TakenCost = 8;

        // Между стояком и плитой помещается счётчик
        private const int ToStove = 3;

        private readonly HouseNetworkBuilder _network;
        private readonly RectInt _bounds;

        // Этаж, у пола которого идёт труба по фасаду
        private readonly int _facade;

        public ApartmentGasPlanner(HousePlan house) {
            _network = new HouseNetworkBuilder(house, NetworkKind.Gas);
            _bounds = _network.Bounds;
            _facade = Mathf.Min(1, _network.Storeys.Count - 1);
        }

        public void Plan() {
            Vector2Int corner = _bounds.min;
            _network.AddInlet(corner, Side.South);
            _network.AddRiser(corner, _facade);
            List<(Vector2Int position, List<(int storey, RoomPlan room, FurniturePlan stove)> kitchens)> risers = new();
            foreach (var kitchens in FindKitchens()) {
                Vector2Int riser = FindRiser(kitchens);
                risers.Add((riser, kitchens));
                _network.AddRiser(riser, Mathf.Max(_facade, kitchens.Max(k => k.storey)), Mathf.Min(_facade, kitchens.Min(k => k.storey)));
            }

            LayFacade(risers.Select(r => r.position).ToList());
            foreach ((Vector2Int position, var kitchens) in risers) {
                foreach ((int storey, RoomPlan room, FurniturePlan stove) in kitchens) {
                    StoreyMap map = _network.Storeys[storey];
                    HashSet<Vector2Int> taken = _network.At(storey).Lines.Keys.ToHashSet();
                    Vector2Int behind = GetWallBehind(stove);
                    _network.AddNode(storey, HouseNodeType.Stove, behind, room.Flat).Device = stove;
                    GasBranch.Lay(_network, storey, room, position, behind, c => map.GetCost(c, room.Flat) + (taken.Contains(c) ? TakenCost : 0));
                }
            }
        }

        // Кухни с плитами друг над другом
        private List<List<(int storey, RoomPlan room, FurniturePlan stove)>> FindKitchens() {
            List<List<(int storey, RoomPlan room, FurniturePlan stove)>> columns = new();
            for (int storey = 0; storey < _network.Storeys.Count; storey++) {
                StoreyMap map = _network.Storeys[storey];
                foreach (FurniturePlan stove in map.Plan.Furniture.Where(f => f.Type == FurnitureType.KitchenStove)) {
                    if (map.GetRoom(stove.Footprint.position) is not { Flat: > 0 } room) {
                        continue;
                    }

                    var column = columns.Find(c => c[0].room.Bounds.Overlaps(room.Bounds));
                    if (column == null) {
                        column = new List<(int, RoomPlan, FurniturePlan)>();
                        columns.Add(column);
                    }

                    column.Add((storey, room, stove));
                }
            }

            return columns;
        }

        private static Vector2Int GetWallBehind(FurniturePlan stove) => new(stove.Footprint.xMin, stove.Footprint.yMax);

        // У наружной стены кухни, сбоку от окна
        private Vector2Int FindRiser(List<(int storey, RoomPlan room, FurniturePlan stove)> kitchens) {
            RectInt room = kitchens[0].room.Bounds;
            RectInt walls = new(room.xMin - 1, room.yMin - 1, room.width + 2, room.height + 2);
            int bottom = Mathf.Min(_facade, kitchens.Min(k => k.storey)), top = kitchens.Max(k => k.storey);
            float GetScore(Vector2Int cell) {
                float score = 0f;
                foreach ((int _, RoomPlan _, FurniturePlan stove) in kitchens) {
                    Vector2Int way = GetWallBehind(stove) - cell;
                    int distance = Mathf.Abs(way.x) + Mathf.Abs(way.y);
                    score += (distance + Mathf.Max(0, ToStove - distance) * 4f) / kitchens.Count;
                }

                for (int storey = bottom; storey <= top; storey++) {
                    score += (_network.Storeys[storey].IsWall(cell) ? 0f : BadPlace * 100f) + (_network.Storeys[storey].IsUnderWindow(cell) ? BadPlace : 0f);
                }

                return score;
            }

            return walls.GetCells().Where(c => IsAtEdge(c, _bounds) && IsAtEdge(c, walls)).OrderBy(GetScore).ThenBy(c => c.x).ThenBy(c => c.y).First();
        }

        private static bool IsAtEdge(Vector2Int cell, RectInt rect) => cell.x == rect.xMin || cell.x == rect.xMax - 1 || cell.y == rect.yMin || cell.y == rect.yMax - 1;

        // По переднему фасаду от угла до угла, по остальным — до последней кухни
        private void LayFacade(List<Vector2Int> risers) {
            Dictionary<Vector2Int, WireSides> lines = _network.At(_facade).Lines;
            Vector2Int near = _bounds.min, far = _bounds.max - Vector2Int.one;
            Lay(near, new Vector2Int(far.x, near.y));
            List<Vector2Int> rest = risers.Where(r => r.y != near.y).ToList(), atBack = rest.Where(r => r.y == far.y).ToList();
            List<int> atLeft = rest.Where(r => r.x == near.x).Select(r => r.y).ToList(), atRight = rest.Where(r => r.x == far.x && r.y != far.y).Select(r => r.y).ToList();
            if (atBack.Count > 0) {
                atLeft.Add(far.y);
                Lay(new Vector2Int(near.x, far.y), new Vector2Int(atBack.Max(r => r.x), far.y));
            }

            if (atLeft.Count > 0) {
                Lay(near, new Vector2Int(near.x, atLeft.Max()));
            }

            if (atRight.Count > 0) {
                Lay(new Vector2Int(far.x, near.y), new Vector2Int(far.x, atRight.Max()));
            }

            void Lay(Vector2Int from, Vector2Int to) => HouseNetworkBuilder.LayStraight(lines, from, to);
        }
    }
}
