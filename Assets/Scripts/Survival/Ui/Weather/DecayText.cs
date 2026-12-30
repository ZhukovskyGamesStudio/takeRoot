using LevelGeneration;
using UnityEngine;

namespace Survival {
    // Отключения города словами
    public static class DecayText {
        private const float HoursInDay = 24f;

        public static string Get(CityDecayStep step) => Localization.Get(step.IsOutage ? "{0}: перебои через {1}" : "{0}: конец через {1}", GetNameKey(step.Kind), GetTime(step.HoursLeft));

        public static string GetHappened(CityDecayStep step) => Localization.Get(step.IsOutage ? "{0}: перебои в городе" : "{0}: город больше не подаёт", GetNameKey(step.Kind));

        public static string GetNameKey(NetworkKind kind) {
            return kind switch {
                NetworkKind.HighVoltage or NetworkKind.MidVoltage or NetworkKind.LowVoltage => "Ток",
                NetworkKind.Lighting => "Фонари",
                NetworkKind.Telecom => "Связь",
                NetworkKind.Heat => "Отопление",
                NetworkKind.HotWater => "Горячая вода",
                NetworkKind.Gas => "Газ",
                NetworkKind.Sewer or NetworkKind.Storm => "Стоки",
                _ => "Вода"
            };
        }

        public static string GetAdviceKey(NetworkKind kind) {
            return kind switch {
                NetworkKind.HighVoltage or NetworkKind.MidVoltage or NetworkKind.LowVoltage => "Роботам понадобится свой ток: генератор и зарядные места",
                NetworkKind.Heat or NetworkKind.HotWater => "Растениям понадобится своё тепло: печка, занавес в проём, утеплённые окна",
                NetworkKind.Gas or NetworkKind.Lighting or NetworkKind.Telecom or NetworkKind.Sewer or NetworkKind.Storm => "Проживём и без этого",
                _ => "Растениям понадобится запас воды: наполните баки и кулеры"
            };
        }

        private static string GetTime(float hours) {
            return hours >= 2f * HoursInDay ? Localization.Get("{0} дн", Mathf.FloorToInt(hours / HoursInDay)) : Localization.Get("{0} ч", Mathf.Max(1, Mathf.RoundToInt(hours)));
        }
    }
}
