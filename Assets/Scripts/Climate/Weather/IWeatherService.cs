using System;
using System.Collections.Generic;
using UniRx;

namespace Survival {
    public interface IWeatherService : IService {
        IReadOnlyReactiveProperty<Season> Season { get; }
        IReadOnlyReactiveProperty<WeatherType> Weather { get; }

        // Счёт с единицы
        int DayOfSeason { get; }
        int DaysInSeason { get; }

        float OutdoorTemperature { get; }
        float OutdoorHumidity { get; }

        // Солнце вместе с временем суток, сезоном и тучами, 0…1
        float Sunlight { get; }

        // Что ждёт в ближайшие сутки, ближнее первым
        IReadOnlyList<WeatherForecast> Forecast { get; }

        // Сколько ещё продлится нынешняя погода
        float HoursOfCurrent { get; }

        // Насколько земля мокрая после дождя, 0…1
        float Wetness { get; }

        // 0 — тишь, 1 — метёт
        float Wind { get; }

        // Насколько земля укрыта снегом, 0…1
        float SnowCover { get; }

        // Час суток
        float Hour { get; }

        // Игровых часов с прошлого кадра. При переводе часов ноль, вместо него приходит Jumped
        float HoursPassed { get; }
        event Action Jumped;

        // Цвет неба и длина дня для картинки
        SkyLook Sky { get; }

        // Для отладки и съёмки
        void Force(WeatherType weather, float hours);
        void SetDay(int day);
    }

    public struct WeatherForecast {
        public WeatherType Weather;
        // Через сколько часов начнётся
        public float HoursLeft;

        // Одно число для всех панелей
        public int Hours => UnityEngine.Mathf.Max(1, UnityEngine.Mathf.RoundToInt(HoursLeft));
        public float Temperature;
    }
}
