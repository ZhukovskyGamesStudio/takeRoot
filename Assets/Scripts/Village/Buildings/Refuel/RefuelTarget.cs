using Survival;

namespace AI.Node.Jobs {
    public static class RefuelTarget {
        public static Burner GetBurner(this Settler_Refuel data) => data.Target as Burner;
    }
}
