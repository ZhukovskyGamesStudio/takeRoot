namespace LevelGeneration {
    // Электричество в доме: ввод, щиты на этажах, квартирные щитки, розетки и лампы
    public static class BuildingPowerPlanner {
        public static void Plan(HousePlan house) {
            HouseNetworksPlanner.AddDraftInlet(house, NetworkKind.LowVoltage);
        }
    }
}
