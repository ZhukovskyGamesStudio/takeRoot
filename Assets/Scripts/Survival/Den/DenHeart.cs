using UnityEngine;

namespace Survival {
    // Насколько медведь привязан к берлоге. Сытная еда далеко отсюда, холод, свет и шум по ночам отваживают
    public class DenHeart {
        private const float Full = 100f;
        private static readonly float[] Marks = { 75f, 50f, 25f };

        private readonly DenConfig _config;
        private readonly DangerNews _news;

        public float Attachment { get; private set; } = Full;

        public DenHeart(DenConfig config, DangerNews news) {
            _config = config;
            _news = news;
        }

        public void Recover(float hours) {
            // Решил уйти — уже не передумает
            if (Attachment <= 0f) {
                return;
            }

            Attachment = Mathf.Min(Full, Attachment + _config.RecoverPerDay * hours / 24f);
        }

        public void Weaken(float amount, string reason) {
            float before = Attachment;
            Attachment = Mathf.Max(0f, Attachment - amount);
            foreach (float mark in Marks) {
                if (before > mark && Attachment <= mark && Attachment > 0f) {
                    _news.Tell(NotificationType.Info, "Медведю всё меньше нравится берлога: {0}. Держится на {1}%", Localization.Get(reason), Mathf.RoundToInt(Attachment));
                    return;
                }
            }
        }
    }
}
