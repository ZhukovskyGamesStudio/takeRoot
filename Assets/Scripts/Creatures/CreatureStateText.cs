namespace Survival {
    public static class CreatureStateText {
        // Русский ключ перевода
        public static string GetText(this CreatureState state) => state switch {
            CreatureState.Resting => "Отдыхает",
            CreatureState.Roaming => "Бродит",
            CreatureState.Following => "Идёт за своими",
            CreatureState.Eating or CreatureState.EatingBait => "Ест",
            CreatureState.GoingToSleep => "Идёт спать",
            CreatureState.Sleeping => "Спит",
            CreatureState.Hibernating => "Спячка",
            CreatureState.Alert => "Прислушивается",
            CreatureState.Investigating => "Идёт проверить",
            CreatureState.Lingering => "Осматривается",
            CreatureState.Baited => "Учуял еду",
            CreatureState.Fleeing => "Убегает",
            CreatureState.Flying or CreatureState.Landing => "Летит",
            CreatureState.Warning => "Злится",
            CreatureState.Chasing => "Гонится",
            CreatureState.Striking => "Бьёт",
            CreatureState.Calming => "Успокаивается",
            CreatureState.Trapped => "В ловушке",
            CreatureState.Stunned => "Оглушён",
            _ => "Уходит"
        };
    }
}
