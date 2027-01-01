namespace Survival {
    // Ступень настроения словом: одно и то же слово на всех панелях
    public static class MoodText {
        public static string GetKey(MoodConfig config, float mood) {
            return mood < config.Broken ? "на грани срыва" : mood < config.Sad ? "грустит" : mood <= config.Happy ? "в порядке" : "в восторге";
        }
    }
}
