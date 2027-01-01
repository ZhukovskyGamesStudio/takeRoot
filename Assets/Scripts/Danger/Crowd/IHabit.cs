namespace Survival {
    // Куда человек идёт, когда его ничто не отвлекает
    public interface IHabit {
        bool IsDone { get; }
        void Walk(GiantWalker walker, float speed);

        // Отвлёкся и теперь возвращается к своему
        void Return(GiantWalker walker);
    }
}
