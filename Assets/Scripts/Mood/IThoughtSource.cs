using System.Collections.Generic;

namespace Survival {
    // Система, от которой у поселенца возникают мысли: климат, комната, характер, погода, артефакт.
    // Зовётся примерно раз в секунду на поселенца
    public interface IThoughtSource {
        void Collect(AI.Settler settler, List<Thought> thoughts);
    }
}
