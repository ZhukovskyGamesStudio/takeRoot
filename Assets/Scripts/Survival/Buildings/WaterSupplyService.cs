using System.Linq;
using LevelGeneration;
using UnityEngine;

namespace Survival {
    public class WaterSupplyService : IWaterSupplyService {
        // Столько снега уже можно набрать и растопить
        private const float EnoughSnow = 0.2f, NoticeInterval = 120f;

        private readonly ICityDecayService _city;
        private readonly IWeatherService _weather;
        private readonly INotificationsService _notifications;
        private float _nextNoticeTime;

        private bool IsFree => _city.IsRunning(NetworkKind.ColdWater) || _weather.SnowCover > EnoughSnow || _weather.Weather.Value.IsWet();
        private static WaterTank FullTank => ActiveObjects<WaterTank>.All.FirstOrDefault(t => t.HasWater);

        public WaterSupplyService(ICityDecayService city, IWeatherService weather, INotificationsService notifications) {
            _city = city;
            _weather = weather;
            _notifications = notifications;
        }

        public bool HasWater {
            get {
                bool hasWater = IsFree || FullTank != null;
                if (!hasWater && Time.unscaledTime >= _nextNoticeTime) {
                    _nextNoticeTime = Time.unscaledTime + NoticeInterval;
                    _notifications.NewNotification?.Invoke(new NotificationData {
                        Type = NotificationType.Alarm, IsDeletable = true,
                        Message = Localization.Get("Воды взять негде: ни кранов, ни дождя. Поставьте бак и ждите непогоды")
                    });
                }

                return hasWater;
            }
        }

        public bool TryTake(float amount) {
            if (IsFree) {
                return true;
            }

            WaterTank tank = FullTank;
            if (tank == null) {
                return false;
            }

            tank.Take(amount);
            return true;
        }
    }
}
