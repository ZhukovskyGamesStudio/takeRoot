using UnityEngine;

namespace Survival {
    [CreateAssetMenu(fileName = "ChoicesConfig", menuName = "Scriptable Objects/Survival/ChoicesConfig")]
    public class ChoicesConfig : ScriptableObject {
        [field: Header("Когда спрашивать"), SerializeField]
        public Vector2 HoursBetween { get; private set; } = new(26f, 40f);

        // После любого окна, хоть бы и с гостем, даём отдышаться
        [field: SerializeField]
        public float HoursAfterDialog { get; private set; } = 6f;

        // Ночью все спят, спор лучше начинать днём
        [field: SerializeField]
        public Vector2 DayHours { get; private set; } = new(8f, 20f);

        [field: Header("Спор об угле"), SerializeField]
        public int FuelPortion { get; private set; } = 8;

        [field: SerializeField]
        public float FuelCharge { get; private set; } = 60f;

        // Тепло печки — 6
        [field: SerializeField]
        public float FuelHeat { get; private set; } = 6f;

        [field: SerializeField]
        public float FuelHours { get; private set; } = 36f;

        // Выше растениям уже душно
        [field: SerializeField]
        public float PlantsLimit { get; private set; } = 25f;

        // Роботам неприятно, но ещё не опасно
        [field: SerializeField]
        public float RobotsLimit { get; private set; } = 27f;

        [field: Header("Тепло из-под пола"), SerializeField]
        public float BreathHeat { get; private set; } = 5f;

        [field: SerializeField]
        public float BreathHours { get; private set; } = 48f;

        [field: SerializeField]
        public int BreathPlanks { get; private set; } = 10;

        [field: SerializeField]
        public float ReversedSnowHours { get; private set; } = 6f;

        [field: Header("Медный дождь"), SerializeField]
        public float CopperRainHours { get; private set; } = 5f;

        [field: SerializeField]
        public float CopperRainCharge { get; private set; } = 40f;

        [field: SerializeField]
        public float ClearHours { get; private set; } = 10f;

        [field: Header("Сколько часов помнят решение"), SerializeField]
        public float MemoryHours { get; private set; } = 48f;
    }
}
