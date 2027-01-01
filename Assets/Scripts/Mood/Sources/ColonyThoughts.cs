using System.Collections.Generic;
using UnityEngine;

namespace Survival {
    // «Радость пробуждения» тает, а запросы растут вместе с колонией: без новых удобств со временем становится хуже
    public class ColonyThoughts : IThoughtSource {
        private const float Noticeable = 0.5f;

        private readonly SurvivalClock _clock;
        private readonly MoodConfig _config;

        public ColonyThoughts(SurvivalClock clock, MoodConfig config) {
            _clock = clock;
            _config = config;
        }

        public void Collect(AI.Settler settler, List<Thought> thoughts) {
            float joy = _config.AwakeningJoy * Mathf.Clamp01(1f - _clock.DaysPassed / _config.AwakeningDays);
            if (joy > Noticeable) {
                thoughts.Add(new Thought("радость пробуждения", joy));
            }

            float expectations = Mathf.Min((ActiveObjects<AI.Settler>.All.Count - _config.ModestColony) * _config.ExpectationsPerSettler, _config.MaxCrowdExpectations) +
                                 Mathf.Min(CountComforts() * _config.ExpectationsPerBuilding, _config.MaxWealthExpectations);
            if (expectations > Noticeable) {
                thoughts.Add(new Thought("хочет жить лучше", -expectations, "Колония растёт, и запросы вместе с ней: нужны музыка, свет и простор."));
            }
        }

        private static int CountComforts() {
            return ActiveObjects<Bed>.All.Count + ActiveObjects<CareStation>.All.Count + ActiveObjects<Cooler>.All.Count + ActiveObjects<ILeisurePlace>.All.Count;
        }
    }
}
