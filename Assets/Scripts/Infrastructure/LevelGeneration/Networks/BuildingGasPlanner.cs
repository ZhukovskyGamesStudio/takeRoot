namespace LevelGeneration {
    // Газ: ввод, стояки по кухням, плиты и котёл
    public static class BuildingGasPlanner {
        public static void Plan(HousePlan house) {
            if (house.HasGas) {
                HouseNetworksPlanner.AddDraftInlet(house, NetworkKind.Gas);
            }
        }
    }
}
