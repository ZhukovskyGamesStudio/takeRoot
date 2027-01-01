namespace Survival {
    // Зимние и весенние решения, где расы хотят разного
    public interface IChoiceService : IService {
        // Спросить сейчас, не дожидаясь срока: для отладки и съёмки. false — подходящего повода нет
        bool Offer();
    }
}
