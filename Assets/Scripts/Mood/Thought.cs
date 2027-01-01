namespace Survival {
    // Одна причина хорошего или плохого настроения. Key — русский текст, он же ключ перевода
    public class Thought {
        public string Key;
        public float Value;

        // Сколько игровых часов ещё помнится. null — пока причина на месте
        public float? HoursLeft;

        public Thought() { }

        public Thought(string key, float value) {
            Key = key;
            Value = value;
        }
    }
}
