using UnityEngine;

namespace Survival {
    [CreateAssetMenu(fileName = "GoalsConfig", menuName = "Scriptable Objects/Survival/GoalsConfig")]
    public class GoalsConfig : ScriptableObject {
        [field: SerializeField]
        public SurvivalDialogView DialogPrefab { get; private set; }

        // Комнат стартового дома, которые надо обойти
        [field: SerializeField]
        public int RoomsToExplore { get; private set; } = 6;

        // Раньше этого дня о зиме не напоминаем
        [field: SerializeField]
        public int WinterReminderDay { get; private set; } = 5;

        [field: Header("Готовность к зиме"), SerializeField]
        public int FuelForWinter { get; private set; } = 40;

        [field: SerializeField]
        public int WaterForPlant { get; private set; } = 25;

        [field: SerializeField]
        public int ChargeForRobot { get; private set; } = 60;

        // Слабее греют и сами поселенцы, и включённые приборы
        [field: SerializeField]
        public float StoveHeat { get; private set; } = 4f;

        [field: SerializeField]
        public float WarmRoom { get; private set; } = 15f;
    }
}
