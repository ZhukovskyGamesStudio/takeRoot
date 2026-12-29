using System;
using UnityEngine;

namespace LevelGeneration {
    // Телевидение и интернет: ввод, шкаф, стояк, роутеры и розетки
    public static class BuildingTelecomPlanner {
        public static void Plan(HousePlan house) {
            if (house.IsApartments) {
                new ApartmentTelecomPlanner(house).PlanAll();
            } else if (house.IsPublic) {
                new SchoolTelecomPlanner(house).PlanAll();
            } else if (BuildingPowerPlanner.HasPower(house) && house.Scheme != HouseScheme.Garages) {
                new SingleTelecomPlanner(house).PlanAll();
            }
        }

        public static FurniturePlan GetRack(HousePlan house) => house.Basement?.Furniture.Find(f => f.Type == FurnitureType.TelecomRack);

        // Оптика приходит к шкафу подвала. Кабели от ввода к нему и от него к стоякам лежат в подвале открыто, их ведёт BasementNetworksPlanner
        public static void AddRackInlet(HousePlan house, FurniturePlan rack) {
            const float height = 4f;
            int along = StoreyParts.GetAlong(house, rack.Footprint.position);
            Inlets.Add(house, NetworkKind.Telecom, Inlets.GetSide(house), along);
            HouseNetwork network = new() { Kind = NetworkKind.Telecom, Part = TelecomPart.Trunk };
            network.Nodes.Add(new HouseNode { Type = HouseNodeType.TelecomRack, Position = rack.Footprint.position, Height = height, Device = rack });
            house.Basement.Networks.Add(network);
        }

        // Стояк этажа и кабель от него к коробке
        public static void AddRiser(TelecomStorey storey, HouseNetwork trunk, HouseNode box, Vector2Int riser, bool isGoingUp, Func<Vector2Int, bool> isOpen) {
            trunk.Nodes.Add(box);
            new WallRouter(isOpen, trunk.Lines, box.Position, _ => 1f).Lay(riser);
            trunk.Nodes.Add(new HouseNode { Type = HouseNodeType.Riser, Position = riser, Height = isGoingUp ? WiringPlan.RunHeight : 0f });
            storey.Taken.Add(riser);
        }
    }
}
