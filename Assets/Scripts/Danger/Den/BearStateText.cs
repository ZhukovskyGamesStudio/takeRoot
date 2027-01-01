namespace Survival {
    public static class BearStateText {
        public static string GetText(this BearState state, bool isAsleep) => state switch {
            BearState.Sleeping => isAsleep ? "Спит" : "Идёт спать",
            BearState.Hibernating => "Спячка",
            BearState.Roaming => "Бродит",
            BearState.Eating => "Ест",
            BearState.Investigating => "Идёт на шум",
            BearState.Sniffing => "Принюхивается",
            BearState.Roaring => "Злится",
            BearState.Chasing => "Гонится",
            BearState.Striking => "Бьёт лапой",
            BearState.CalmingDown => "Успокаивается",
            BearState.Baited => "Учуял приманку",
            BearState.Trapped => "В ловушке",
            BearState.Stunned => "Оглушён",
            _ => "Уходит"
        };
    }
}
