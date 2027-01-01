using System;
using System.Collections.Generic;
using LevelGeneration;
using UnityEngine;

namespace Survival {
    [CreateAssetMenu(fileName = "CityDecayConfig", menuName = "Scriptable Objects/Survival/CityDecayConfig")]
    public class CityDecayConfig : ScriptableObject {
        // По порядку. Час считается от полуночи первого дня: день 5, 14 часов — это 4 × 24 + 14
        [field: SerializeField]
        public List<CityDecayEvent> Events { get; private set; } = new() {
            new CityDecayEvent { Kind = NetworkKind.LowVoltage, Day = 5, Hour = 14f, OutageHours = 5f },
            new CityDecayEvent { Kind = NetworkKind.LowVoltage, Day = 6, Hour = 19f, OutageHours = 9f },
            new CityDecayEvent { Kind = NetworkKind.ColdWater, Day = 7, Hour = 10f, OutageHours = 8f },
            new CityDecayEvent { Kind = NetworkKind.LowVoltage, Day = 8, Hour = 8f, OutageHours = 12f },
            new CityDecayEvent { Kind = NetworkKind.LowVoltage, Day = 9, Hour = 18f },
            new CityDecayEvent { Kind = NetworkKind.Heat, Day = 10, Hour = 20f, OutageHours = 10f },
            new CityDecayEvent { Kind = NetworkKind.Heat, Day = 12, Hour = 9f },
            new CityDecayEvent { Kind = NetworkKind.Gas, Day = 13, Hour = 12f },
            new CityDecayEvent { Kind = NetworkKind.ColdWater, Day = 14, Hour = 12f }
        };

        [field: SerializeField]
        [field: Tooltip("На сколько часов событие может сдвинуться в обе стороны, чтобы партии не были одинаковыми")]
        public float SpreadHours { get; private set; } = 4f;

        [field: SerializeField]
        [field: Tooltip("За сколько часов отключение появляется в панели погоды")]
        public float WarningHours { get; private set; } = 24f;
    }

    [Serializable]
    public class CityDecayEvent {
        // Чем отмирает: вместе с током гаснут фонари и связь, вместе с теплом пропадает горячая вода
        public NetworkKind Kind;
        public int Day;
        public float Hour;

        // 0 — навсегда
        public float OutageHours;
    }
}
