using System.Collections.Generic;
using UnityEngine;

namespace LevelGeneration {
    // Электричество в доме: ввод, щиты на этажах, квартирные щитки, розетки и лампы
    public static class BuildingPowerPlanner {
        public static void Plan(HousePlan house) {
            if (house.IsPrivate) {
                // Проводку частному дому прокладывает WiringPlanner. Счётчик висит на стене, обращённой к улице
                Vector2Int meter = house.Wiring.Points.Find(p => p.Type == WirePointType.Meter).Position;
                house.Inlets.Add(new HouseInlet { Kind = NetworkKind.LowVoltage, Position = meter, Side = GetStreetSide(house) });
            } else if (house.IsApartments) {
                new ApartmentPowerPlanner(house).PlanAll();
            } else if (HasPower(house)) {
                new PublicPowerPlanner(house).PlanAll();
            }
        }

        // В сараях света нет, а в трансформаторной будке ток не потребляют
        public static bool HasPower(HousePlan house) => !house.IsSheds && house.Scheme != HouseScheme.Transformer;

        // С какой стороны от частного дома улица
        public static Side GetStreetSide(HousePlan house) {
            Vector2Int meter = house.Wiring.Points.Find(p => p.Type == WirePointType.Meter).Position;
            return house.IsInside(meter + Vector2Int.down) ? Side.North : Side.South;
        }

        // Кабель от ввода к щиту под полом: от стены поперёк дома, потом вдоль
        public static void LayInlet(HousePlan house, Dictionary<Vector2Int, WireSides> under, NetworkKind kind, Vector2Int board) {
            Side side = Inlets.GetSide(house);
            int along = StoreyParts.GetAlong(house, board);
            HouseInlet inlet = Inlets.Add(house, kind, side, along, along);
            UnderFloor.LayComb(under, house.IsEndOn, house.IsEndOn ? board.x : board.y, new[] { inlet.Position, board });
        }
    }
}
