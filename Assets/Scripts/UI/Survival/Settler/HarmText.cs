namespace Survival {
    // Вред от места словами: на панели поселенца и в предупреждениях
    public static class HarmText {
        public static string GetNameKey(Harm harm) => harm switch { Harm.Cold => "замерзает", Harm.Heat => "перегрев", _ => "ржавчина" };

        public static string GetManyKey(Harm harm) => harm switch { Harm.Cold => "Мёрзнут", Harm.Heat => "Перегреваются", _ => "Ржавеют" };

        public static string GetAdviceKey(Harm harm) => harm switch {
            Harm.Cold => "Отведите их в тёплую комнату: печка, занавес в проём, утеплённое окно",
            Harm.Heat => "Отведите их в прохладную комнату: подвал, вентилятор, перекрытая батарея",
            _ => "Отведите их под крышу, в сухую комнату"
        };
    }
}
