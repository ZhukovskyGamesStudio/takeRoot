using LevelGeneration;
using UnityEngine;

namespace Survival {
    // Генератор питает дом, внутри которого или у стены которого стоит. Чем больше приборов, тем прожорливее
    public class Generator : Burner {
        private const float IdleRate = 0.5f, RatePerLoad = 0.2f, LoadInterval = 1f;

        private float _load, _nextLoadTime;
        private bool _isFeeding;

        public override string NameKey => "генератор";
        protected override string WorkingKey => "даёт ток в дом";
        protected override float BurnRate => IdleRate + RatePerLoad * _load;

        protected override void Update() {
            base.Update();
            if (IsWorking != _isFeeding) {
                Feed(IsWorking);
            }

            if (IsHost && Time.time >= _nextLoadTime) {
                _nextLoadTime = Time.time + LoadInterval;
                _load = Home.GetLoad(Home.FindHouse(Cell));
            }
        }

        private void OnDestroy() {
            if (_isFeeding && gameObject.scene.isLoaded) {
                Feed(false);
            }
        }

        private void Feed(bool isOn) {
            _isFeeding = isOn;
            Home.SetOwnSource(Cell, NetworkKind.LowVoltage, this, isOn);
        }
    }
}
