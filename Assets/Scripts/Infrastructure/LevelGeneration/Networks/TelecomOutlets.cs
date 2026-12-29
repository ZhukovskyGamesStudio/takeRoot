using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Розетки телевизора и интернета: где их ставят и как к ним ведут кабель
    public static class TelecomOutlets {
        // Не там, где уже электрическая розетка, и лучше не вплотную к ней
        private const float HiddenPenalty = 1f, BesideSocketPenalty = 2f;

        private static readonly Vector2Int[] Steps = { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left };

        // Комната, где смотрят телевизор, а без него жилая или хотя бы рабочая
        private static readonly RoomType[] Rooms = { RoomType.LivingRoom, RoomType.Bedroom, RoomType.Study, RoomType.StaffRoom, RoomType.HeatPoint, RoomType.Storeroom, RoomType.Shop, RoomType.Kitchen };

        public static HouseNode Find(HousePlan plan, int flat, HashSet<Vector2Int> taken) {
            FurniturePlan tv = plan.Furniture.Find(f => f.Type is FurnitureType.TvTable or FurnitureType.TvTableBack);
            RoomPlan room = tv != null ? plan.GetRoom(tv.Footprint.position) : plan.Rooms.Where(r => System.Array.IndexOf(Rooms, r.Type) >= 0).OrderBy(r => System.Array.IndexOf(Rooms, r.Type)).First();
            return Place(plan, room, tv, flat, taken);
        }

        public static HouseNode Place(HousePlan plan, RoomPlan room, FurniturePlan tv, int flat, HashSet<Vector2Int> taken) {
            Vector2 near = tv?.Footprint.center ?? room.Bounds.center;
            Vector2Int place = plan.Walls.Where(w => !taken.Contains(w) && Steps.Any(s => room.Cells.Contains(w + s)))
                .OrderBy(w => (w + Vector2.one / 2f - near).magnitude + (room.Cells.Contains(w + Vector2Int.down) ? 0f : HiddenPenalty) + (Steps.Any(s => taken.Contains(w + s)) ? BesideSocketPenalty : 0f))
                .ThenBy(w => w.x).ThenBy(w => w.y).First();
            taken.Add(place);
            return new HouseNode { Type = HouseNodeType.Outlet, Position = place, Flat = flat, Device = tv };
        }

        public static HouseNetwork AddNetwork(HousePlan storey) {
            HouseNetwork network = new() { Kind = NetworkKind.Telecom };
            storey.Networks.Add(network);
            return network;
        }

        // Розетки, щиты и всё остальное, на чём кабелю нельзя кончаться
        public static HashSet<Vector2Int> GetTaken(HousePlan storey) => storey.Wiring.Points.Where(p => p.Type != WirePointType.Lamp).Select(p => p.Position).ToHashSet();
    }
}
