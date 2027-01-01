using UnityEngine;

namespace Survival {
    [CreateAssetMenu(fileName = "GoalsConfig", menuName = "Scriptable Objects/Survival/GoalsConfig")]
    public class GoalsConfig : ScriptableObject {
        // Комнат стартового дома, которые надо обойти
        [field: SerializeField]
        public int RoomsToExplore { get; private set; } = 6;

        [field: SerializeField]
        public int HousesToExplore { get; private set; } = 2;

        // Раньше этого дня о зиме не напоминаем
        [field: SerializeField]
        public int WinterReminderDay { get; private set; } = 5;
    }
}
