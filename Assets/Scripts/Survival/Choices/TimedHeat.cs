using UnityEngine;

namespace Survival {
    // Тепло на время, в карточке помещения стоит под своим именем
    public class TimedHeat : INamedClimateSource {
        public string NameKey { get; set; }
        public Vector2Int Cell { get; set; }
        public float Heat { get; set; }

        // Греет только до этой температуры: в маленькой комнате тепло иначе копится до опасного
        public float FullHeat { get; set; }
        public float Limit { get; set; }
        public float Moisture => 0f;
        public float Light => 0f;

        // Игровой час, когда кончится
        public float EndHour { get; set; }
    }
}
