using System.Collections.Generic;

namespace Survival {
    // Беды выживания в общем списке предупреждений: кому плохо от места, где он стоит, и кто грустит
    public class SurvivalWarnings {
        // С этой доли шкалы вред уже заметен
        private const float WarningHarm = 0.25f;

        private readonly IHealthService _health;
        private readonly IMoodService _mood;
        private readonly MoodConfig _moodConfig;

        public SurvivalWarnings(IWarningsService warnings, INotificationsService notifications, IHealthService health, IMoodService mood, MoodConfig moodConfig, ICityDecayService decay, IGoalService goals) {
            _health = health;
            _mood = mood;
            _moodConfig = moodConfig;
            foreach (Harm harm in new[] { Harm.Cold, Harm.Heat, Harm.Rust }) {
                warnings.Add(NotificationType.Alarm, settlers => GetHarmed(harm, settlers));
            }

            warnings.Add(NotificationType.Warning, GetSad);
            decay.Happened += step => notifications.Show(NotificationType.Alarm, DecayText.GetHappened(step), null, DecayText.GetAdviceKey(step.Kind));
            goals.Completed += goal => notifications.Show(NotificationType.Info, Localization.Get("Цель достигнута: {0}", goal.Title));
        }

        private WarningData GetHarmed(Harm harm, List<AI.Settler> settlers) {
            return WarningData.Of(HarmText.GetManyKey(harm), settlers, s => _health.GetExposure(s, harm) >= WarningHarm, HarmText.GetAdviceKey(harm));
        }

        private WarningData GetSad(List<AI.Settler> settlers) {
            return WarningData.Of("Грустят", settlers, s => _mood.GetMood(s) < _moodConfig.Sad, "Выберите поселенца: рядом с ним написано, чего ему не хватает");
        }
    }
}
