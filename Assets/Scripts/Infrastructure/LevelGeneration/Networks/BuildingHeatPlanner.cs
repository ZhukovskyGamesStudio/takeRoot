namespace LevelGeneration {
    // Отопление: ввод, разводка, стояки и радиаторы
    public static class BuildingHeatPlanner {
        public static void Plan(HousePlan house) {
            if (!house.IsPrivate && !(house.IsUtility && !house.IsShop)) {
                HouseNetworksPlanner.AddDraftInlet(house, NetworkKind.Heat);
            }
        }
    }
}
