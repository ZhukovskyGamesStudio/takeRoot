namespace Survival {
    // Скорость ходьбы и ход времени поселенца: раны, испуг и то, во что он вляпался
    public class SettlerTempo {
        private const float PanicSpeed = 1.25f;

        private readonly IWoundService _wounds;
        private readonly IThreatService _threats;

        public SettlerTempo(IWoundService wounds, IThreatService threats) {
            _wounds = wounds;
            _threats = threats;
        }

        public void Apply(AI.Settler settler, float speed, float timeRate) {
            settler.TimeRate = timeRate;
            if (settler.Mover is Mover mover) {
                bool isPanicking = _threats.GetThreat(settler) != null;
                mover.SpeedFactor = speed * _wounds.GetSpeed(settler) * (isPanicking ? PanicSpeed : 1f);
            }
        }
    }
}
