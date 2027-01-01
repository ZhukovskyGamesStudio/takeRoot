using System;
using UnityEngine;

namespace Survival {
    // Что нужно растению и как оно отвечает на место, где стоит. По этой формуле живут и грядки, и проращиватель.
    // В плохом месте растение сначала растёт медленнее, потом стоит, потом чахнет
    [Serializable]
    public class PlantNeeds {
        // Меньшая доля полного света — темно
        private const float DarkShare = 0.1f, DimShare = 0.3f, SlowSpeed = 0.5f;

        // Чуть холоднее терпимого растение чахнет, но в четыре раза медленнее, чем на сильном морозе
        private const float MildHarm = 0.25f;

        // Игровые часы при полном свете и в тепле
        public float GrowHours = 9.5f;
        public float DryHours = 4f;
        public float HealHours = 10f;

        // За столько часов гибнет от жажды или сильного мороза, под медным дождём и в полной темноте
        public float WitherHours = 16f, BurnHours = 12f, DarkHours = 120f;

        // Доля полной земли, которую дождь наливает за час
        public float RainPerHour = 0.6f;

        // Суше — просит полива и растёт медленнее
        public float ThirstyWater = 0.3f;
        public float FullLight = 0.35f;

        // Ниже первой и выше четвёртой не растёт, между второй и третьей растёт в полную силу
        public Vector4 Temperatures = new(5f, 14f, 27f, 36f);

        // За этими границами чахнет
        public Vector2 Bearable = new(0f, 42f);

        // На столько градусов за границей мороз уже сильный
        public float SevereDegrees = 10f;

        // 1 — тепло, светло и мокро
        public float GetSpeed(PlantPlace place, float water) {
            return GetWarmth(place) * Mathf.Clamp01(place.Light / FullLight) * Mathf.Clamp01(water / ThirstyWater);
        }

        public bool CanStart(PlantPlace place) => GetWarmth(place) > 0f;

        // За час
        public float GetWaterChange(PlantPlace place) => place.IsRained ? RainPerHour : -1f / DryHours;

        // За час. Беды складываются, а без них растение поправляется
        public float GetHealthChange(PlantPlace place, float water) {
            float excess = Mathf.Max(Bearable.x - place.Temperature, place.Temperature - Bearable.y);
            float harm = excess > 0f ? Mathf.Clamp(excess / SevereDegrees, MildHarm, 1f) / WitherHours : 0f;
            harm += water <= 0f ? 1f / WitherHours : 0f;
            harm += place.IsBurned ? 1f / BurnHours : 0f;
            harm += place.Light < FullLight * DarkShare ? 1f / DarkHours : 0f;
            return harm > 0f ? -harm : 1f / HealHours;
        }

        public string GetStateKey(PlantPlace place, float water) {
            // Сначала то, от чего полив не спасёт
            if (place.IsBurned) {
                return "медный дождь";
            }

            if (GetWarmth(place) <= 0f) {
                return place.Temperature > Temperatures.w ? "слишком жарко" : place.Temperature < Bearable.x ? "мёрзнет" : "холодно";
            }

            if (water <= ThirstyWater) {
                return "сохнет";
            }

            return place.Light < FullLight * DimShare ? "темно" : GetSpeed(place, water) < SlowSpeed ? "медленно" : "растёт";
        }

        private float GetWarmth(PlantPlace place) {
            return Mathf.Min(Mathf.InverseLerp(Temperatures.x, Temperatures.y, place.Temperature), Mathf.InverseLerp(Temperatures.w, Temperatures.z, place.Temperature));
        }
    }
}
