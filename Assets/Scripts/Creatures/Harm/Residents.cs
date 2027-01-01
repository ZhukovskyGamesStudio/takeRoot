using System.Collections.Generic;

namespace Survival {
    // Поселенцы и гости у дома: звери их не различают
    public static class Residents {
        public static IEnumerable<AI.Settler> All {
            get {
                foreach (AI.Settler settler in ActiveObjects<AI.Settler>.All) {
                    yield return settler;
                }

                foreach (IVisitor visitor in ActiveObjects<IVisitor>.All) {
                    yield return visitor.Settler;
                }
            }
        }
    }
}
