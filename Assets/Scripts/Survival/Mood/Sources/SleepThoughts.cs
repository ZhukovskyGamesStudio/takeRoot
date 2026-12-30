using System.Collections.Generic;
using UnityEngine;

namespace Survival {
    // Пока поселенец спит, запоминаем, как ему спалось, а утром это остаётся с ним на полдня
    public class SleepThoughts : IThoughtSource {
        private const float MinSleepHours = 1f;
        private const float RememberHours = 14f;
        private const float HumRadius = 7f;
        private const float BadShare = 0.4f;

        private readonly Neighbourhood _neighbourhood;
        private readonly SettlerComfort _comfort;
        private readonly IClimateService _climate;
        private readonly IWeatherService _weather;
        private readonly ITraitService _traits;
        private readonly IMoodService _mood;
        private readonly SurvivalClock _clock;
        private readonly Dictionary<AI.Settler, Night> _nights = new();

        public SleepThoughts(Neighbourhood neighbourhood, SettlerComfort comfort, IClimateService climate, IWeatherService weather, ITraitService traits, IMoodService mood, SurvivalClock clock) {
            _neighbourhood = neighbourhood;
            _comfort = comfort;
            _climate = climate;
            _weather = weather;
            _traits = traits;
            _mood = mood;
            _clock = clock;
        }

        public void Collect(AI.Settler settler, List<Thought> thoughts) {
            Settler_Needs needs = settler.Data.needs.Value;
            // У розетки робот тоже «спит», но это не сон
            bool isSleeping = needs.Energy.isSleeping && !needs.SatietyData.isDrinking;
            if (isSleeping) {
                Watch(settler);
            } else if (_nights.Remove(settler, out Night night) && night.Hours >= MinSleepHours) {
                WakeUp(settler, night);
            }
        }

        private void Watch(AI.Settler settler) {
            if (!_nights.TryGetValue(settler, out Night night)) {
                _nights[settler] = night = new Night { Time = Time.time };
            }

            float hours = (Time.time - night.Time) / _clock.SecondsInHour;
            night.Time = Time.time;
            night.Hours += hours;
            night.GroundHours += settler.Data.targets.Bed == null ? hours : 0f;
            night.HumHours += HasHummingNear(settler) ? hours : 0f;
            night.QuietHours += _weather.Weather.Value == WeatherType.QuietHour ? hours : 0f;
            (float min, float max) = _comfort.GetBearable(settler);
            float temperature = _climate.GetTemperature(settler.PosOnGrid);
            night.ColdHours += temperature < min ? hours : 0f;
            night.HotHours += temperature > max ? hours : 0f;
        }

        private bool HasHummingNear(AI.Settler settler) {
            foreach (AI.Settler other in _neighbourhood.GetNear(settler, HumRadius)) {
                if (_traits.Has(other, SettlerTrait.Humming)) {
                    return true;
                }
            }

            return false;
        }

        private void WakeUp(AI.Settler settler, Night night) {
            bool isBad = Remember(settler, night, night.GroundHours, "спал на голой земле", -7f);
            isBad |= Remember(settler, night, night.HumHours, "кто-то гудел всю ночь", -7f);
            isBad |= Remember(settler, night, night.ColdHours, "мёрз во сне", -6f);
            isBad |= Remember(settler, night, night.HotHours, "душная ночь", -6f);
            isBad |= Remember(settler, night, night.QuietHours, "странные сны", -5f);
            if (!isBad) {
                _mood.Remember(settler, "хорошо выспался", 6f, RememberHours);
            }
        }

        private bool Remember(AI.Settler settler, Night night, float hours, string key, float value) {
            if (hours < night.Hours * BadShare) {
                return false;
            }

            _mood.Remember(settler, key, value, RememberHours);
            return true;
        }

        private class Night {
            public float Time, Hours, GroundHours, HumHours, ColdHours, HotHours, QuietHours;
        }
    }
}
