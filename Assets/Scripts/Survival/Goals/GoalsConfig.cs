using System;
using System.Collections.Generic;
using UnityEngine;

namespace Survival {
    [CreateAssetMenu(fileName = "GoalsConfig", menuName = "Scriptable Objects/Survival/GoalsConfig")]
    public class GoalsConfig : ScriptableObject {
        [field: SerializeField]
        public SurvivalDialogView DialogPrefab { get; private set; }

        // Комнат стартового дома, которые надо обойти
        [field: SerializeField]
        public int RoomsToExplore { get; private set; } = 6;

        // Своих шкафов хватает на два дня, дальше кормит только разведка
        [field: SerializeField]
        public int FarRoomsToExplore { get; private set; } = 20;

        [field: SerializeField]
        public int HousesToExplore { get; private set; } = 2;

        // Раньше этого дня о зиме не напоминаем
        [field: SerializeField]
        public int WinterReminderDay { get; private set; } = 5;

        [field: Header("Готовность к зиме"), SerializeField]
        public int FuelForWinter { get; private set; } = 40;

        [field: SerializeField]
        public int WaterForPlant { get; private set; } = 25;

        [field: SerializeField]
        public int ChargeForRobot { get; private set; } = 60;

        [field: SerializeField]
        public float WarmRoom { get; private set; } = 15f;

        // С этого дня цели рождаются и сами: из запасов, комнат и находок
        [field: Header("Цели от положения дел"), SerializeField]
        public int StateGoalsDay { get; private set; } = 8;

        // Сколько часов горит печка от одной штуки. Те же числа, что в префабе печки
        [field: SerializeField]
        public List<FuelTime> FuelHours { get; private set; } = new() {
            new FuelTime { Type = ResourceType.Coal, Hours = 5f },
            new FuelTime { Type = ResourceType.Biofuel, Hours = 5f },
            new FuelTime { Type = ResourceType.Planks, Hours = 1.5f }
        };

        // Ниже этой привязанности медведя пора дожимать
        [field: SerializeField]
        public float WeakAttachment { get; private set; } = 50f;
    }

    [Serializable]
    public class FuelTime {
        public ResourceType Type;
        public float Hours;
    }
}
