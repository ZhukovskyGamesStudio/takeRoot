namespace Survival {
    // Вред от места словами: на панели поселенца и в предупреждениях
    public static class HarmText {
        public static string GetNameKey(Harm harm) => harm switch { Harm.Cold => "замерзает", Harm.Heat => "перегрев", _ => "ржавчина" };

        public static string GetManyKey(Harm harm) => harm switch { Harm.Cold => "Мёрзнут", Harm.Heat => "Перегреваются", _ => "Ржавеют" };
    }
}
