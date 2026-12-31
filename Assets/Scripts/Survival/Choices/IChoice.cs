namespace Survival {
    // Одно решение на двоих: повод и окно с ответами
    public interface IChoice {
        bool CanOffer();
        SurvivalDialog Create();
    }
}
