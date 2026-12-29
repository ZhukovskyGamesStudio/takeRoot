using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Связь одного этажа по кускам: каждый кусок — своё дерево кабеля от своей коробки или роутера
    public class TelecomStorey {
        // Кабель от роутера обходит тот, что к нему пришёл: иначе кажется, что розетка подключена мимо него
        private const float BesideFeedCost = 5f;

        // Номер разводки по комнатам там, где квартир нет: по нему линза разводит её с оптикой на соседние дорожки
        public const int OwnFlat = 1;

        public readonly HousePlan Plan;

        // Занятые клетки стен: розетки, щиты, стояки
        public readonly HashSet<Vector2Int> Taken;
        private readonly HouseNetwork _network = new() { Kind = NetworkKind.Telecom };

        public TelecomStorey(HousePlan plan) {
            Plan = plan;
            Taken = TelecomOutlets.GetTaken(plan);
            plan.Networks.Add(_network);
        }

        public HouseNetwork AddPart(TelecomPart type, int flat = 0, HouseNode source = null) {
            HouseNetwork part = new() { Kind = NetworkKind.Telecom, Part = type, Flat = flat, Source = source };
            _network.Parts.Add(part);
            return part;
        }

        // Кусок от source до каждого из ends по стенам. avoid — кабель, рядом с которым лучше не идти
        public HouseNetwork Lay(TelecomPart type, int flat, HouseNode source, IReadOnlyList<HouseNode> ends, Func<Vector2Int, bool> isOpen, Func<Vector2Int, float> getCost, HouseNetwork avoid = null) {
            HouseNetwork part = AddPart(type, flat, source);
            WallRouter router = new(isOpen, part.Lines, source.Position, c => getCost(c) + (avoid != null && avoid.Lines.ContainsKey(c) ? BesideFeedCost : 0f));
            foreach (HouseNode end in ends.OrderBy(e => (e.Position - source.Position).sqrMagnitude)) {
                part.Nodes.Add(end);
                router.Lay(end.Position);
            }

            return part;
        }

        // Повесить коробку. То, что не на видной стене, рисуется только в линзе
        public HouseNode HangBox(WallItemType type, BoardPlace place) {
            WallItemPlan item = null;
            if (place.IsSeen) {
                item = new WallItemPlan { Type = type, Position = place.Position };
                Plan.WallItems.Add(item);
            }

            Taken.Add(place.Position);
            return new HouseNode { Type = type == WallItemType.TelecomBox ? HouseNodeType.TelecomBox : HouseNodeType.FloorTelecomBox, Position = place.Position, Height = place.IsSeen ? RoomWiring.GetMiddle(type) : 0f, Item = item };
        }

        // Когда все куски проложены: этаж целиком
        public void Finish() {
            foreach (HouseNetwork part in _network.Parts) {
                _network.Lines.Merge(part.Lines);
                _network.Under.Merge(part.Under);
                _network.Nodes.AddRange(part.Nodes);
            }
        }
    }
}
