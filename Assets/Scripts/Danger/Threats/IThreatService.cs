using System.Collections.Generic;
using UnityEngine;

namespace Survival {
    public interface IThreatService : IService {
        void Add(IThreat threat);
        void Remove(IThreat threat);

        // От кого этому поселенцу пора бежать, null — спокойно
        IThreat GetThreat(AI.Settler settler);
        IReadOnlyList<IThreat> Threats { get; }
    }

    // Тот, от кого бегут: медведь или обезумевший человек
    public interface IThreat {
        Vector2Int Cell { get; }

        // Ближе этого поселенцы убегают. 0 — сейчас не опасен
        float FearRadius { get; }

        // За кем гонится
        AI.Settler Prey { get; }
    }
}
