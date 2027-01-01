using UnityEngine;

namespace Survival {
    // Корень интерфейса выживания. Кладётся в общий канвас позади всплывающих окон
    public class SurvivalUiView : MonoBehaviour {
        [field: SerializeField]
        public WeatherView Weather { get; private set; }

        [field: SerializeField]
        public GoalsView Goals { get; private set; }

        [field: SerializeField]
        public MoodView Mood { get; private set; }

        [field: SerializeField]
        public RoomCardView RoomCard { get; private set; }

        [field: SerializeField]
        public WorkTableView WorkTable { get; private set; }

        [field: SerializeField]
        public ClimateLegendView Legend { get; private set; }

        [field: SerializeField]
        public HintView Hint { get; private set; }
    }
}
