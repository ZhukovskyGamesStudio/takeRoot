using UnityEngine;

namespace Survival {
    [CreateAssetMenu(fileName = "ClimateConfig", menuName = "Scriptable Objects/Survival/ClimateConfig")]
    public class ClimateConfig : ScriptableObject {
        // Сколько тепла уходит за игровой час через клетку при разнице в градус. Комната в 100 клеток от 100 таких остывает на градус
        [field: Header("Тепло через клетку"), SerializeField]
        public float OuterWall { get; private set; } = 0.3f;

        [field: SerializeField]
        public float InnerWall { get; private set; } = 0.2f;

        [field: SerializeField]
        public float Window { get; private set; } = 1.35f;

        [field: SerializeField]
        public float Door { get; private set; } = 0.7f;

        [field: SerializeField]
        public float Opening { get; private set; } = 11f;

        // Проём прямо на улицу
        [field: SerializeField]
        public float OuterOpening { get; private set; } = 7f;

        [field: SerializeField]
        public float Ceiling { get; private set; } = 0.055f;

        [field: SerializeField]
        public float Roof { get; private set; } = 0.08f;

        [field: SerializeField]
        public float FirstFloor { get; private set; } = 0.055f;

        [field: SerializeField]
        [field: Tooltip("Пол и стены подвала в земле")]
        public float BasementGround { get; private set; } = 0.2f;

        [field: SerializeField]
        [field: Tooltip("Бетон подъезда летом держит прохладу")]
        public float StairwellMass { get; private set; } = 0.27f;

        [field: SerializeField]
        public float Stairs { get; private set; } = 5f;

        [field: SerializeField]
        public float GroundTemperature { get; private set; } = 8f;

        [field: SerializeField]
        [field: Tooltip("Дощатые стены сараев и гаражей")]
        public float ThinWalls { get; private set; } = 3f;

        [field: Header("Батареи"), SerializeField]
        public float RadiatorPower { get; private set; } = 8f;

        [field: SerializeField]
        [field: Tooltip("Воду в батареях делают такой, чтобы в квартире было примерно столько")]
        public float RadiatorTarget { get; private set; } = 21f;

        [field: SerializeField]
        public float RadiatorPerDegree { get; private set; } = 0.85f;

        [field: SerializeField]
        [field: Tooltip("Проценты влажности в час, как у IClimateSource")]
        public float RadiatorDrying { get; private set; } = 2f;

        [field: Header("Прочее тепло"), SerializeField]
        [field: Tooltip("Солнце в клетке окна")]
        public float SunInWindow { get; private set; } = 5.6f;

        [field: SerializeField]
        public float RobotHeat { get; private set; } = 0.25f;

        [field: SerializeField]
        public float PlantMoisture { get; private set; } = 0.4f;

        [field: SerializeField]
        [field: Tooltip("Насколько обратный снег греет дома, градусы")]
        public float ReversedSnowHeat { get; private set; } = 3f;

        [field: Header("Рядом с источником"), SerializeField]
        public float NearRadius { get; private set; } = 4f;

        [field: SerializeField]
        [field: Tooltip("Градусов вплотную к источнику на единицу его тепла")]
        public float NearHeat { get; private set; } = 0.8f;

        [field: SerializeField]
        [field: Tooltip("Лампы для растений светят слабее, чем кажется")]
        public float LampLight { get; private set; } = 0.3f;

        [field: Header("Влажность"), SerializeField]
        [field: Tooltip("Влага в стенах и вещах тянет воздух к своей влажности")]
        public float MoistureInWalls { get; private set; } = 0.35f;

        [field: SerializeField]
        public float RoomHumidity { get; private set; } = 45f;

        [field: SerializeField]
        public float BasementHumidity { get; private set; } = 52f;

        [field: SerializeField]
        public float WetRoomHumidity { get; private set; } = 62f;

        [field: Header("Лопнувшие трубы"), SerializeField]
        public float PipeFreezeTemperature { get; private set; } = 0f;

        [field: SerializeField]
        public float PipeWarningTemperature { get; private set; } = 4f;

        [field: SerializeField]
        [field: Tooltip("Столько часов труба терпит мороз")]
        public float HoursBeforeBurst { get; private set; } = 4f;

        [field: SerializeField]
        [field: Range(0f, 1f)]
        [field: Tooltip("Потом столько шансов лопнуть каждый час")]
        public float BurstChancePerHour { get; private set; } = 0.2f;

        [field: SerializeField]
        public int MaxLeaksPerHouse { get; private set; } = 2;

        [field: SerializeField]
        public float LeakMoisture { get; private set; } = 25f;

        [field: SerializeField]
        [field: Tooltip("Сколько раз поселенец берётся за трубу, каждый раз около секунды")]
        public int RepairSteps { get; private set; } = 12;
    }
}
