using System.Collections.Generic;
using System.Linq;

namespace Survival {
    // Погасшая печка убивает растения за сутки, а игрок видит полный склад угля и уверен, что всё в порядке
    public class StoveWarning {
        private const float Patience = 2f;

        private readonly IResourceManager _resources;

        public StoveWarning(IWarningsService warnings, IResourceManager resources) {
            _resources = resources;
            warnings.Add(NotificationType.Alarm, Get);
        }

        private WarningData Get(List<AI.Settler> settlers) {
            Burner cold = ActiveObjects<Burner>.All.FirstOrDefault(b => b.HoursCold >= Patience);
            if (cold == null) {
                return null;
            }

            Dictionary<ResourceType, int> stock = _resources.TotalResources();
            bool hasFuel = cold.Fuels.Any(f => stock.GetValueOrDefault(f) > 0);
            return new WarningData {
                Message = Localization.Get(hasFuel ? "Печка погасла, а топливо есть" : "Печка погасла: топить нечем"),
                Hint = hasFuel ? "Подбросить некому: поднимите кому-нибудь приоритет «вода и ток»" : "Ищите уголь в подвалах и сараях, разбирайте мебель на доски",
                Position = cold.transform.position
            };
        }
    }
}
