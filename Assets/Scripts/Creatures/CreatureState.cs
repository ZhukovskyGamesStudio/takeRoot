namespace Survival {
    // Чем существо занято. По этому же рисуется тело и пишется карточка
    public enum CreatureState : byte {
        Resting,
        Roaming,
        Following,
        Eating,
        GoingToSleep,
        Sleeping,
        Hibernating,
        Alert,
        Investigating,
        Lingering,
        Baited,
        EatingBait,
        Fleeing,
        Flying,
        Landing,
        Warning,
        Chasing,
        Striking,
        Calming,
        Trapped,
        Stunned,
        Leaving
    }
}
