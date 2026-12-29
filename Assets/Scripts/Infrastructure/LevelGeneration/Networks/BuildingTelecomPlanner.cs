namespace LevelGeneration {
    // Телевидение и интернет: ввод, стояк и розетки в квартирах
    public static class BuildingTelecomPlanner {
        public static void Plan(HousePlan house) {
            HouseNetworksPlanner.AddDraftInlet(house, NetworkKind.Telecom);
        }
    }
}
