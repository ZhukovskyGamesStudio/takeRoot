using System.Collections.Generic;
using UnityEngine;

namespace Survival {
    // Свет и земля: без них растение тоскует, но не сразу, а за сутки
    public class NatureThoughts : IThoughtSource {
        private const float MemoryHours = 24f;
        private const float EnoughLight = 0.27f, LittleLight = 0.12f;
        private const float HoursWithoutSoil = 14f;

        private readonly IClimateService _climate;
        private readonly SoilMap _soil;
        private readonly SurvivalClock _clock;
        private readonly Dictionary<AI.Settler, Diary> _diaries = new();

        public NatureThoughts(IClimateService climate, SoilMap soil, SurvivalClock clock) {
            _climate = climate;
            _soil = soil;
            _clock = clock;
        }

        public void Collect(AI.Settler settler, List<Thought> thoughts) {
            if (settler.Race != Race.Plants) {
                return;
            }

            Diary diary = GetDiary(settler);
            float hours = (Time.time - diary.Time) / _clock.SecondsInHour;
            diary.Time = Time.time;
            bool isOnSoil = _soil.IsSoil(settler.PosOnGrid);
            diary.Light = Mathf.Lerp(diary.Light, _climate.GetLight(settler.PosOnGrid), hours / MemoryHours);
            diary.SoilHours = isOnSoil ? 0f : diary.SoilHours + hours;

            if (diary.Light >= EnoughLight) {
                thoughts.Add(new Thought("вдоволь света", 5f));
            } else if (diary.Light < LittleLight) {
                thoughts.Add(new Thought("не хватает света", -8f, "Переселите к окну или на улицу, зимой поможет фитолампа."));
            }

            if (isOnSoil) {
                thoughts.Add(new Thought("под ногами земля", 4f));
            } else if (diary.SoilHours > HoursWithoutSoil) {
                thoughts.Add(new Thought("скучает по земле", -5f, "Поставьте в доме грядку или клумбу."));
            }
        }

        private Diary GetDiary(AI.Settler settler) {
            if (!_diaries.TryGetValue(settler, out Diary diary)) {
                _diaries[settler] = diary = new Diary { Time = Time.time };
            }

            return diary;
        }

        private class Diary {
            public float Time;

            // Среднее за сутки вместе с ночью
            public float Light = (EnoughLight + LittleLight) / 2f;
            public float SoilHours;
        }
    }
}
