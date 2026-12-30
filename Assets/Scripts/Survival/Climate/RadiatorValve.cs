using System.Collections.Generic;
using UniRx;
using UnityEngine;

namespace Survival {
    // Вентиль на батарее: роботам в комнате с горячей батареей жарко
    public class RadiatorValve : IHouseSwitch {
        private readonly IReadOnlyReactiveProperty<bool> _supply;

        public Vector2Int Place { get; }
        public IReadOnlyList<Vector2Int> StandingCells { get; }
        public bool IsOn { get; private set; } = true;
        public bool IsLive => IsOn && _supply.Value;
        public int Number => 0;
        public string NameKey => "вентиль батареи";
        public string StateKey => !IsOn ? "закрыт" : _supply.Value ? "открыт" : "нет тепла";

        public RadiatorValve(Vector2Int place, IReadOnlyList<Vector2Int> standingCells, IReadOnlyReactiveProperty<bool> supply) {
            Place = place;
            StandingCells = standingCells;
            _supply = supply;
        }

        public void Switch() {
            IsOn = !IsOn;
        }
    }
}
