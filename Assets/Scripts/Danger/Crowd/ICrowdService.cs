namespace Survival {
    // Толпа обезумевших — стихия: проходит, как непогода, и о них предупреждают заранее
    public interface ICrowdService : IService {
        // Сколько игровых часов до толпы. null — пока не ожидается
        float? HoursToCrowd { get; }
        bool IsPassing { get; }

        // Для отладки и съёмки
        void Summon();
    }
}
