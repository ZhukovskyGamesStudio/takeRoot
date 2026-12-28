using System.Collections.Generic;
using System.Linq;
using Random = System.Random;

namespace LevelGeneration {
    public static class Households {
        // Сколько таких квартир из ста
        private static readonly Dictionary<Household, int> Shares = new() {
            { Household.Pensioners, 26 },
            { Household.Family, 28 },
            { Household.Couple, 20 },
            { Household.Students, 5 },
            { Household.Tenants, 12 },
            { Household.Renovation, 5 },
            { Household.Vacant, 4 }
        };

        // Номера в LevelGenerationConfig.Styles
        private const int Classic = 0, Granny = 1, Seaside = 2, Seventies = 3, Country = 4, Modern = 5, Fresh = 6, Beige = 7, Rental = 8, Mint = 9, Bare = 10;
        private static readonly Dictionary<Household, int[]> Styles = new() {
            { Household.Pensioners, new[] { Granny, Seventies, Classic, Rental, Country } },
            { Household.Family, new[] { Country, Seaside, Mint, Beige, Seventies, Fresh } },
            { Household.Couple, new[] { Fresh, Modern, Beige, Seaside, Mint } },
            { Household.Students, new[] { Rental, Classic, Granny } },
            { Household.Tenants, new[] { Rental, Beige, Classic, Modern } },
            { Household.Renovation, new[] { Bare } },
            { Household.Vacant, new[] { Rental, Classic, Granny, Seventies } }
        };

        public static bool IsLivedIn(this Household household) => household is not (Household.Renovation or Household.Vacant);

        public static Household Pick(Random random) {
            int left = random.Next(Shares.Values.Sum());
            return Shares.First(s => (left -= s.Value) < 0).Key;
        }

        // Своего дома студенты не снимают и пустым он не стоит
        public static Household PickForHouse(Random random) => random.Pick(new[] { Household.Pensioners, Household.Family, Household.Family, Household.Couple });

        // Отделка, какой ещё нет у соседей, если такая найдётся
        public static int PickStyle(Household household, Random random, IReadOnlyCollection<int> taken) {
            int[] styles = Styles[household], free = styles.Except(taken).ToArray();
            return random.Pick(free.Length > 0 ? free : styles);
        }
    }
}
