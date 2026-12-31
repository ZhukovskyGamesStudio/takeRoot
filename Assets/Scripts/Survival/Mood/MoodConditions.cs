using UnityEngine;

namespace Survival {
    // Срывы и вдохновение. Оба не сразу, а когда настроение продержалось несколько часов: игрок успевает заметить и помочь
    public class MoodConditions {
        private const string CalmKey = "на душе полегчало";

        private readonly MoodConfig _config;
        private readonly MoodService _mood;

        public MoodConditions(MoodConfig config, MoodService mood) {
            _config = config;
            _mood = mood;
        }

        public void Update(SettlerMind mind, float hours) {
            mind.BrokenHours = mind.Mood < _config.Broken ? mind.BrokenHours + hours : 0f;
            mind.HappyHours = mind.Mood > _config.Happy ? mind.HappyHours + hours : 0f;
            mind.PauseHours -= hours;
            mind.BreakdownPauseHours -= hours;
            mind.ConditionHours -= hours;

            switch (mind.Settler.Data.Condition) {
                case AI.SettlerCondition.Breakdown:
                    TryCalmDown(mind);
                    break;
                case AI.SettlerCondition.Inspiration:
                    if (mind.ConditionHours <= 0f || mind.Mood < _config.Sad) {
                        _mood.SetCondition(mind.Settler, AI.SettlerCondition.Neutral);
                    }

                    break;
                default:
                    TryBegin(mind, hours);
                    break;
            }
        }

        private void TryCalmDown(SettlerMind mind) {
            if (mind.ConditionHours > 0f) {
                return;
            }

            _mood.SetCondition(mind.Settler, AI.SettlerCondition.Neutral);
            _mood.Remember(mind.Settler, CalmKey, _config.CalmMood, _config.CalmHours);
        }

        private void TryBegin(SettlerMind mind, float hours) {
            if (mind.BrokenHours >= _config.HoursBeforeBreakdown && mind.BreakdownPauseHours <= 0f && Random.value < _config.BreakdownChance * hours) {
                Begin(mind, AI.SettlerCondition.Breakdown, _config.BreakdownHours);
                mind.BreakdownPauseHours = _config.BreakdownHours + _config.BreakdownPause;
            } else if (mind.HappyHours >= _config.HoursBeforeInspiration && mind.PauseHours <= 0f && Random.value < _config.InspirationChance * hours) {
                Begin(mind, AI.SettlerCondition.Inspiration, _config.InspirationHours);
                mind.PauseHours = _config.InspirationHours + _config.InspirationPause;
            }
        }

        private void Begin(SettlerMind mind, AI.SettlerCondition condition, float hours) {
            mind.ConditionHours = hours;
            _mood.SetCondition(mind.Settler, condition);
        }
    }
}
