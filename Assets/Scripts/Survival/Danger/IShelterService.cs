using UniRx;
using UnityEngine;

namespace Survival {
    public interface IShelterService : IService {
        // Общий сигнал «Затаиться»: все сидят в домах, не шумят и гасят свет
        IReadOnlyReactiveProperty<bool> IsAlarm { get; }
        void SetAlarm(bool isOn);

        // Клетка, где поселенца труднее достать. null — лучше остаться на месте
        Vector2Int? FindRefuge(AI.Settler settler);

        // Уже в доме и не на виду
        bool IsSheltered(AI.Settler settler);
    }
}
