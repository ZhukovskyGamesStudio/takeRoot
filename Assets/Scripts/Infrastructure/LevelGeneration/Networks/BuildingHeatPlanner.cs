using UnityEngine;

namespace LevelGeneration {
    // Отопление: ввод, разводка, стояки и радиаторы
    public static class BuildingHeatPlanner {
        public static void Plan(HousePlan house) {
            if (house.IsPrivate) {
                new PrivateHeatPlanner(house).Plan();
            } else if (house.Scheme == HouseScheme.HeatPoint) {
                // Труба из города, всё остальное в тепловом пункте стоит на полу
                HouseNetworkBuilder network = new(house, NetworkKind.Heat);
                if (InletPlacer.Find(house, network.Bounds, Side.South, c => Mathf.Abs(c.x - house.Size.x / 2f)) is { } inlet) {
                    network.AddInlet(inlet, Side.South);
                }
            } else if (!house.IsUtility || house.IsShop) {
                new CentralHeatPlanner(house).Plan();
            }
        }
    }
}
