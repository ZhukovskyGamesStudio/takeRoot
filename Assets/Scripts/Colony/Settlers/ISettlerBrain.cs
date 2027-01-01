using AI.Node;

namespace AI {
    // Кто решает, чем занят поселенец. Сам поселенец знает только тело: руки, ноги, нужды и приказы
    public interface ISettlerBrain {
        BTNodeState Evaluate();
        void Interrupt();

        // Режим прямого управления сменился
        void SyncMode();
    }

    public interface ISettlerBrainFactory : IService {
        ISettlerBrain CreateBrain(Settler settler);
        BTNode CreateNeeds(Settler settler);
    }
}
