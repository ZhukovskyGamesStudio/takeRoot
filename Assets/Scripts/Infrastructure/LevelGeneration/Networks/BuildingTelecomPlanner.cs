namespace LevelGeneration {
    // Телевидение и интернет: ввод, стояк и розетки в квартирах
    public static class BuildingTelecomPlanner {
        public static void Plan(HousePlan house) {
            if (house.IsApartments) {
                new ApartmentTelecomPlanner(house).PlanAll();
            } else if (BuildingPowerPlanner.HasPower(house) && house.Scheme != HouseScheme.Garages) {
                new PublicTelecomPlanner(house).PlanAll();
            }
        }
    }
}
