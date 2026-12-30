using System.Collections.Generic;
using UnityEngine;

namespace Survival {
    // Что аномалии делают с теми, кто в них попал: и с поселенцами, и с великанами
    public class AnomalyEffects {
        // Самая середина: там обжигает
        private const float Core = 0.65f;

        private readonly AnomalyConfig _config;
        private readonly IWoundService _wounds;
        private readonly IMoodService _mood;
        private readonly SettlerTempo _tempo;
        private readonly DenService _den;
        private readonly CrowdService _crowd;

        public AnomalyEffects(AnomalyConfig config, IWoundService wounds, IMoodService mood, SettlerTempo tempo, DenService den, CrowdService crowd) {
            _config = config;
            _wounds = wounds;
            _mood = mood;
            _tempo = tempo;
            _den = den;
            _crowd = crowd;
        }

        // Раз в полсекунды
        public void Apply(IReadOnlyList<Anomaly> anomalies, float seconds) {
            IReadOnlyList<AI.Settler> settlers = ActiveObjects<AI.Settler>.All;
            for (int i = settlers.Count - 1; i >= 0; i--) {
                AI.Settler settler = settlers[i];
                if (settler.Mover == null || settler.Data.Dead) {
                    continue;
                }

                Anomaly anomaly = Find(anomalies, settler.PosOnGrid);
                _tempo.Apply(settler, GetSpeed(anomaly), anomaly?.Type == AnomalyType.Ripple ? _config.RippleRate : 1f);
                if (anomaly != null) {
                    Affect(settler, anomaly, seconds);
                }
            }

            if (_den.Bear != null) {
                _den.Bear.SpeedFactor = GetSpeed(Find(anomalies, _den.Bear.Cell));
            }

            foreach (MadHuman human in _crowd.Humans) {
                human.SpeedFactor = GetSpeed(Find(anomalies, human.Cell));
            }
        }

        public static Anomaly Find(IReadOnlyList<Anomaly> anomalies, Vector2Int cell) {
            for (int i = 0; i < anomalies.Count; i++) {
                if (Vector2Int.Distance(anomalies[i].Center, cell) <= anomalies[i].Radius) {
                    return anomalies[i];
                }
            }

            return null;
        }

        private float GetSpeed(Anomaly anomaly) => anomaly?.Type switch {
            AnomalyType.Jelly => _config.JellySpeed,
            AnomalyType.Ripple => _config.RippleRate,
            _ => 1f
        };

        private void Affect(AI.Settler settler, Anomaly anomaly, float seconds) {
            bool isInCore = Vector2Int.Distance(anomaly.Center, settler.PosOnGrid) <= anomaly.Radius * Core;
            switch (anomaly.Type) {
                case AnomalyType.Scorcher when isInCore:
                    _wounds.Wound(settler, _config.ScorcherWound * seconds, "обжёгся в жарке");
                    break;
                case AnomalyType.Jelly when isInCore:
                    _wounds.Wound(settler, _config.JellyWound * seconds, "вляпался в студень");
                    break;
                case AnomalyType.Ripple:
                    _mood.Remember(settler, "время здесь тянется", settler.Race == Race.Plants ? 3f : -3f, 2f);
                    break;
            }
        }

        // Разряд бьёт всех внутри круга разом
        public void Discharge(Anomaly anomaly) {
            IReadOnlyList<AI.Settler> settlers = ActiveObjects<AI.Settler>.All;
            for (int i = settlers.Count - 1; i >= 0; i--) {
                AI.Settler settler = settlers[i];
                if (settler.Mover == null || settler.Data.Dead || Vector2Int.Distance(anomaly.Center, settler.PosOnGrid) > anomaly.Radius) {
                    continue;
                }

                bool isRobot = settler.Race == Race.Robots;
                _wounds.Wound(settler, isRobot ? _config.ElectraRobotWound : _config.ElectraPlantWound, "ударило током");
                if (isRobot) {
                    AI.Settler_SatietyData charge = settler.Data.needs.Value.SatietyData;
                    charge.currentSatiety = Mathf.Min(charge.maxSatiety, charge.currentSatiety + _config.ElectraCharge);
                }
            }

            if (_den.Bear != null && Vector2.Distance(anomaly.Center, _den.Bear.Position) <= anomaly.Radius) {
                _den.Bear.Stun();
            }

            foreach (MadHuman human in _crowd.Humans) {
                if (Vector2.Distance(anomaly.Center, human.Position) <= anomaly.Radius) {
                    human.Stun();
                }
            }
        }
    }
}
