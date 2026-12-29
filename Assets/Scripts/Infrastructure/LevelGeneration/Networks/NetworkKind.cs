using System.Collections.Generic;

namespace LevelGeneration {
    // Что идёт по трубе или кабелю. Подача и обратка отопления лежат рядом и считаются одной линией
    public enum NetworkKind {
        // Воздушная линия 110 кВ до городской подстанции
        HighVoltage,

        // 10 кВ от подстанции до трансформаторных будок
        MidVoltage,

        // 0,4 кВ от будки до домов
        LowVoltage,
        Lighting,
        Telecom,
        Heat,

        // Из теплового пункта вместе с отоплением
        HotWater,
        ColdWater,
        Sewer,
        Storm,
        Gas
    }

    public static class NetworkKinds {
        private const float DefaultGap = 1f;

        // Просветы между соседними сетями в метрах, по таблице расстояний строительных норм
        private static readonly Dictionary<(NetworkKind, NetworkKind), float> Gaps = new() {
            { (NetworkKind.ColdWater, NetworkKind.Sewer), 1.5f }, { (NetworkKind.ColdWater, NetworkKind.Storm), 1.5f }, { (NetworkKind.ColdWater, NetworkKind.Gas), 1f }, { (NetworkKind.Heat, NetworkKind.ColdWater), 1.5f },
            { (NetworkKind.Telecom, NetworkKind.ColdWater), 0.5f }, { (NetworkKind.LowVoltage, NetworkKind.ColdWater), 0.5f }, { (NetworkKind.Sewer, NetworkKind.Storm), 0.4f }, { (NetworkKind.Sewer, NetworkKind.Gas), 1f },
            { (NetworkKind.LowVoltage, NetworkKind.Sewer), 0.5f }, { (NetworkKind.Telecom, NetworkKind.Sewer), 0.5f }, { (NetworkKind.LowVoltage, NetworkKind.Storm), 0.5f }, { (NetworkKind.Telecom, NetworkKind.Storm), 0.5f },
            { (NetworkKind.LowVoltage, NetworkKind.Gas), 1f }, { (NetworkKind.Telecom, NetworkKind.Gas), 1f }, { (NetworkKind.Heat, NetworkKind.Gas), 2f }, { (NetworkKind.LowVoltage, NetworkKind.Telecom), 0.5f },
            { (NetworkKind.LowVoltage, NetworkKind.Heat), 2f }, { (NetworkKind.Telecom, NetworkKind.Heat), 1f }
        };

        public static bool IsPower(this NetworkKind kind) => kind <= NetworkKind.Lighting;

        // Течёт от домов, а не к ним
        public static bool IsDrain(this NetworkKind kind) => kind is NetworkKind.Sewer or NetworkKind.Storm;

        // Сколько метров земли должно остаться между двумя сетями
        public static float GetGap(NetworkKind a, NetworkKind b) {
            (a, b) = (Simplify(a), Simplify(b));
            // Одинаковые кабели лежат в одной траншее
            return a == b ? 0f : Gaps.GetValueOrDefault((a, b), Gaps.GetValueOrDefault((b, a), DefaultGap));
        }

        private static NetworkKind Simplify(NetworkKind kind) => kind switch {
            NetworkKind.HighVoltage or NetworkKind.MidVoltage or NetworkKind.Lighting => NetworkKind.LowVoltage,
            // Горячая вода лежит в одном канале с отоплением
            NetworkKind.HotWater => NetworkKind.Heat,
            _ => kind
        };
    }
}
