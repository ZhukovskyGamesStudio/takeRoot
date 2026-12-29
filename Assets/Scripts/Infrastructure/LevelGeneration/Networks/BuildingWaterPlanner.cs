namespace LevelGeneration {
    // Холодная и горячая вода: ввод, стояки, квартирные краны и приборы
    public static class BuildingWaterPlanner {
        public static void Plan(HousePlan house) {
            HouseNetworksPlanner.AddDraftInlet(house, NetworkKind.ColdWater);
        }
    }
}
