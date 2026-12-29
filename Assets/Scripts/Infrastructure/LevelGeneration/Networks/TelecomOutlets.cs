using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Розетки телевизора и интернета: где их ставят
    public static class TelecomOutlets {
        // Не там, где уже электрическая розетка, и лучше не вплотную к ней
        private const float HiddenPenalty = 1f, BesideSocketPenalty = 2f;

        // Дальше от роутера розетки в той же комнате уже нужны свои, а ближе хватает одной на соседние приборы
        private const int SharedReach = 3;

        private static readonly Vector2Int[] Steps = { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left };

        // Комната, где смотрят телевизор, а без него жилая или хотя бы рабочая
        private static readonly RoomType[] Rooms = { RoomType.LivingRoom, RoomType.Bedroom, RoomType.Study, RoomType.StaffRoom, RoomType.HeatPoint, RoomType.Storeroom, RoomType.Shop, RoomType.Kitchen };

        // Розетка у телевизора, а если его нет, то в главной комнате
        public static HouseNode Find(HousePlan plan, int flat, HashSet<Vector2Int> taken) {
            FurniturePlan tv = plan.Furniture.Find(f => IsTv(f.Type));
            RoomPlan room = tv != null ? plan.GetRoom(tv.Footprint.position) : plan.Rooms.Where(r => System.Array.IndexOf(Rooms, r.Type) >= 0).OrderBy(r => System.Array.IndexOf(Rooms, r.Type)).First();
            return Place(plan, room, tv, flat, taken);
        }

        // Все места, куда тянут кабель от роутера: телевизоры, компьютеры, касса и кабинеты
        public static List<HouseNode> FindAll(HousePlan plan, int flat, HashSet<Vector2Int> taken) {
            List<HouseNode> outlets = new();
            foreach (FurniturePlan device in plan.Furniture.Where(f => IsTv(f.Type) || f.Type is FurnitureType.ComputerDesk or FurnitureType.ShopCheckout or FurnitureType.ShopCounter).OrderBy(f => f.Position.x).ThenBy(f => f.Position.y)) {
                RoomPlan room = plan.GetRoom(device.Footprint.position);
                // Кассы стоят в ряд, и кабель к ним один. У приборов рядом общая двойная розетка
                bool isShared = outlets.Any(o => o.Device != null && plan.GetRoom(o.Device.Footprint.position) == room && (IsCheckout(device.Type) && IsCheckout(o.Device.Type) || (o.Device.Footprint.center - device.Footprint.center).magnitude <= SharedReach));
                if (room != null && !isShared) {
                    outlets.Add(Place(plan, room, device, flat, taken));
                }
            }

            foreach (RoomPlan room in plan.Rooms.Where(r => r.Type == RoomType.Study && outlets.All(o => plan.GetRoom(o.Device.Footprint.position) != r)).ToList()) {
                outlets.Add(Place(plan, room, null, flat, taken));
            }

            return outlets;
        }

        public static HouseNode Place(HousePlan plan, RoomPlan room, FurniturePlan device, int flat, HashSet<Vector2Int> taken) {
            Vector2 near = device?.Footprint.center ?? room.Bounds.center;
            Vector2Int place = plan.Walls.Where(w => !taken.Contains(w) && Steps.Any(s => room.Cells.Contains(w + s)))
                .OrderBy(w => (w + Vector2.one / 2f - near).magnitude + (room.Cells.Contains(w + Vector2Int.down) ? 0f : HiddenPenalty) + (Steps.Any(s => taken.Contains(w + s)) ? BesideSocketPenalty : 0f))
                .ThenBy(w => w.x).ThenBy(w => w.y).First();
            taken.Add(place);
            return new HouseNode { Type = HouseNodeType.Outlet, Position = place, Flat = flat, Device = device };
        }

        // Розетки, щиты и всё остальное, на чём кабелю нельзя кончаться
        public static HashSet<Vector2Int> GetTaken(HousePlan storey) => storey.Wiring.Points.Where(p => p.Type != WirePointType.Lamp).Select(p => p.Position).ToHashSet();

        private static bool IsTv(FurnitureType type) => type is FurnitureType.TvTable or FurnitureType.TvTableBack;
        private static bool IsCheckout(FurnitureType type) => type is FurnitureType.ShopCheckout or FurnitureType.ShopCounter;
    }
}
