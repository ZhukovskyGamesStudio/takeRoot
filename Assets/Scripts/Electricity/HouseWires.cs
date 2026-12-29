using LevelGeneration;

// Проводка одного этажа дома, поставленного на карту
public class HouseWires : HouseStorey {
    // Щиток у всех этажей один
    public HousePower Power;

    public WiringPlan Plan => House.Wiring;

    // Провод приходит от столба, а не из-под земли
    public bool IsFromPole;
}
