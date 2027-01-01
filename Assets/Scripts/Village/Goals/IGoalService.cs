using System;
using System.Collections.Generic;

namespace Survival {
    public interface IGoalService : IService {
        IReadOnlyList<Goal> Current { get; }
        event Action Changed;
    }

    public class Goal {
        public Phrase Title;

        // None — общая цель обоих игроков
        public Race Race;

        public int Progress, Target = 1;
        public bool IsDone => Progress >= Target;
    }
}
