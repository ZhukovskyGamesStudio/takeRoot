using System.Linq;
using Random = System.Random;

namespace LevelGeneration {
    // Какой многоквартирный дом стоит под шатровой крышей, а какой под плоской
    public static class PitchedRoofs {
        // По числу этажей: два, три, четыре и пять. Шатровая бывает только у кирпичных, поэтому среди всех четырёхэтажных их меньше половины
        private static readonly float[] Shares = { 0.75f, 0.6f, 0.8f, 0.3f };
        private const int Lowest = 2;

        public static bool Has(PlacedHouse house, HouseStyle style) {
            if (!house.Plan.IsApartments || house.Plan.IsTall || style.HipRoof.Front == null) {
                return false;
            }

            int floors = house.Plan.AllStoreys.Count() - Lowest;
            // Случайность своя, от места дома: от неё не сдвигается двор и у обоих игроков она одна
            return style.FlatRoof == null || floors < Shares.Length && floors >= 0 && new Random(house.Position.x * 7919 ^ house.Position.y * 397).Chance(Shares[floors]);
        }
    }
}
