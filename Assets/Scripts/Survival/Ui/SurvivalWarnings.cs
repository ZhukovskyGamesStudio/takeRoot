using System.Collections.Generic;

namespace Survival {
    // Беды выживания в общем списке предупреждений: кому плохо от места, где он стоит, и кто грустит
    public class SurvivalWarnings {
        private const float Sad = 35f;

        private readonly IClimateService _climate;
        private readonly IMoodService _mood;
        private readonly INotificationsService _notifications;
        private readonly ICityDecayService _decay;

        public SurvivalWarnings(IWarningsService warnings, INotificationsService notifications, IClimateService climate, IMoodService mood, ICityDecayService decay, IGoalService goals) {
            _climate = climate;
            _mood = mood;
            _notifications = notifications;
            _decay = decay;
            warnings.Add(NotificationType.Alarm, GetFreezing);
            warnings.Add(NotificationType.Alarm, GetOverheated);
            warnings.Add(NotificationType.Warning, GetSad);
            _decay.Happened += step => _notifications.Show(NotificationType.Alarm, DecayText.GetHappened(step), null, DecayText.GetAdviceKey(step.Kind));
            goals.Completed += goal => _notifications.Show(NotificationType.Info, Localization.Get("Цель достигнута: {0}", goal.Title));
        }

        private WarningData GetFreezing(List<AI.Settler> settlers) {
            return WarningData.Of("Мёрзнут", settlers, s => _climate.GetTemperature(s.PosOnGrid) < Comfort.Get(s.Race).DangerMin, "Отведите их в тёплую комнату: печка, занавес в проём, утеплённое окно");
        }

        private WarningData GetOverheated(List<AI.Settler> settlers) {
            return WarningData.Of("Перегреваются", settlers, s => _climate.GetTemperature(s.PosOnGrid) > Comfort.Get(s.Race).DangerMax, "Отведите их в прохладную комнату: подвал, вентилятор, перекрытая батарея");
        }

        private WarningData GetSad(List<AI.Settler> settlers) {
            return WarningData.Of("Грустят", settlers, s => _mood.GetMood(s) < Sad, "Выберите поселенца: рядом с ним написано, чего ему не хватает");
        }
    }
}
