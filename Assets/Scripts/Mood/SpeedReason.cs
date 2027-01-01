namespace Survival {
    // Почему поселенец работает быстрее или медленнее обычного
    public struct SpeedReason {
        // Русский текст, он же ключ перевода
        public string Key;

        // Множитель: 1 — не влияет
        public float Factor;

        public SpeedReason(string key, float factor) {
            Key = key;
            Factor = factor;
        }
    }
}
