namespace LevelGeneration {
    // Газ: ввод, стояки по кухням, плиты и котёл
    public static class BuildingGasPlanner {
        public static void Plan(HousePlan house) {
            if (!house.HasGas) {
                return;
            }

            if (house.IsPrivate) {
                new PrivateGasPlanner(house).Plan();
            } else {
                new ApartmentGasPlanner(house).Plan();
            }
        }
    }
}
