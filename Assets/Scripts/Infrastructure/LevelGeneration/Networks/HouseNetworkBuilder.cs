using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Собирает одну сеть сразу по всем этажам. Узлы и линии в одной клетке этажа соединены, стояки соединяют этажи,
    // а стояк первого этажа — ещё и трубы в стене с теми, что под полом
    public class HouseNetworkBuilder {
        private readonly NetworkKind _kind;
        private readonly Dictionary<HousePlan, HouseNetwork> _networks = new();

        public readonly IReadOnlyList<StoreyMap> Storeys;

        public HousePlan House => Storeys[0].Plan;

        // Дом без пристроенных тамбуров и мастерской, вместе со стенами
        public readonly RectInt Bounds;

        public HouseNetworkBuilder(HousePlan house, NetworkKind kind) {
            _kind = kind;
            Storeys = house.AllStoreys.Select(p => new StoreyMap(p)).ToList();
            Bounds = house.IsApartments || house.IsPrivate ? house.GetBlocks()[0] : new RectInt(Vector2Int.zero, house.Size);
        }

        public HouseNetwork At(int storey) {
            HousePlan plan = Storeys[storey].Plan;
            if (!_networks.TryGetValue(plan, out HouseNetwork network)) {
                network = new HouseNetwork { Kind = _kind };
                _networks[plan] = network;
                plan.Networks.Add(network);
            }

            return network;
        }

        public HouseNode AddNode(int storey, HouseNodeType type, Vector2Int position, int flat = 0, float height = 0f) {
            HouseNode node = new() { Type = type, Position = position, Flat = flat, Height = height };
            At(storey).Nodes.Add(node);
            return node;
        }

        // Вместе с предметом на стене. Узел посередине предмета
        public HouseNode AddItem(int storey, HouseNodeType type, WallItemPlan item, int flat = 0) {
            WallItemShape shape = WallItemShapes.Get(item.Type);
            HouseNode node = AddNode(storey, type, item.Position + Vector2Int.right * (shape.Width / 2), flat, shape.Bottom + shape.Height / 2f);
            node.Item = item;
            return node;
        }

        public void AddRiser(Vector2Int position, int top, int bottom = 0) {
            for (int storey = bottom; storey <= top; storey++) {
                AddNode(storey, HouseNodeType.Riser, position);
            }
        }

        public void AddInlet(Vector2Int position, Side side) {
            House.Inlets.Add(new HouseInlet { Kind = _kind, Position = position, Side = side });
            AddNode(0, HouseNodeType.Inlet, position);
        }

        // Прямой участок, сразу с обоими концами
        public static void LayStraight(Dictionary<Vector2Int, WireSides> lines, Vector2Int from, Vector2Int to) {
            lines[from] = lines.GetValueOrDefault(from);
            Vector2Int step = new(System.Math.Sign(to.x - from.x), System.Math.Sign(to.y - from.y));
            for (Vector2Int cell = from; cell != to; cell += step) {
                lines.Connect(cell, cell + step);
            }
        }

        // Трубы одной квартиры прокладывают отдельно, чтобы она не подключилась к соседским
        public void AddLines(int storey, Dictionary<Vector2Int, WireSides> lines) {
            Dictionary<Vector2Int, WireSides> all = At(storey).Lines;
            foreach ((Vector2Int cell, WireSides sides) in lines) {
                all[cell] = all.GetValueOrDefault(cell) | sides;
            }
        }
    }
}
