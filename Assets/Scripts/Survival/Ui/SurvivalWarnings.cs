using System.Collections.Generic;
using UnityEngine;

namespace Survival {
    // Беды выживания в общем списке предупреждений: кому плохо от места, где он стоит, и кто грустит
    public class SurvivalWarnings {
        // С этой доли шкалы вред уже заметен
        private const float WarningHarm = 0.25f;

        private readonly IHealthService _health;
        private readonly IMoodService _mood;
        private readonly MoodConfig _moodConfig;
        private int _starters;

        public SurvivalWarnings(IWarningsService warnings, INotificationsService notifications, IHealthService health, IMoodService mood, MoodConfig moodConfig, IGoalService goals, IPopulationService population) {
            _health = health;
            _mood = mood;
            _moodConfig = moodConfig;
            foreach (Harm harm in new[] { Harm.Cold, Harm.Heat, Harm.Rust }) {
                warnings.Add(NotificationType.Alarm, settlers => GetHarmed(harm, settlers));
            }

            warnings.Add(NotificationType.Warning, GetSad);
            mood.ConditionChanged += (settler, condition) => {
                Vector2 place = settler.transform.position;
                if (condition == AI.SettlerCondition.Breakdown) {
                    notifications.Show(NotificationType.Alarm, Localization.Get("{0}: срыв", settler.Data.names.Name), place, Localization.Get("Приказов не слушает, это пройдёт. Настроение поднимут отдых и удобная комната"));
                } else if (condition == AI.SettlerCondition.Inspiration) {
                    notifications.Show(NotificationType.Info, Localization.Get("{0}: вдохновение", settler.Data.names.Name), place, Localization.Get("Работает заметно быстрее: дайте важное дело"));
                }
            };
            goals.Completed += goal => notifications.Show(NotificationType.Info, Localization.Get("Цель достигнута: {0}", goal.Title), hint: "Следующая цель уже в списке справа");
            population.Arrived += settler => {
                // С кем начали партию, те не новенькие
                int starters = population.CountArrived(SettlerOrigin.Start);
                if (starters == _starters) {
                    notifications.Show(NotificationType.Info, Localization.Get("{0}: новый поселенец", settler.Data.names.Name), settler.transform.position, "Поставьте ему постель и проверьте таблицу приоритетов");
                }

                _starters = starters;
            };
            population.Died += settler => notifications.Show(NotificationType.Alarm, Localization.Get("{0} больше нет с нами", settler.Data.names.Name), settler.transform.position, "Друзья будут горевать: дайте им отдых");
        }

        private WarningData GetHarmed(Harm harm, List<AI.Settler> settlers) {
            return WarningData.Of(HarmText.GetManyKey(harm), settlers, s => _health.GetExposure(s, harm) >= WarningHarm, HarmText.GetAdviceKey(harm));
        }

        private WarningData GetSad(List<AI.Settler> settlers) {
            return WarningData.Of("Грустят", settlers, s => _mood.GetMood(s) < _moodConfig.Sad, "Выберите поселенца: рядом с ним написано, чего ему не хватает");
        }
    }
}
