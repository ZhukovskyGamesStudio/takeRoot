namespace LevelGeneration {
    // Канализация: сливы приборов, стояки и выпуски
    public static class BuildingDrainPlanner {
        public static void Plan(HousePlan house) {
            HouseNetworksPlanner.AddDraftInlet(house, NetworkKind.Sewer);
        }
    }
}
