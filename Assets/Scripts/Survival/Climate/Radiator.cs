using UniRx;
using UnityEngine;

namespace Survival {
    // Батарея в комнате: греет, пока до дома доходит тепло и открыт её вентиль
    public class Radiator {
        public Vector2Int Cell;

        // У частного дома котёл, и вместо теплосети ему нужен газ
        public IReadOnlyReactiveProperty<bool> Supply;

        // null, если вентиля не видно: такую отключают только вместе с домом
        public RadiatorValve Valve;

        public bool IsWorking => Supply.Value && Valve is not { IsOn: false };
    }
}
