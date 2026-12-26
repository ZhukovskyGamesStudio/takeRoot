using System;
using System.Collections.Generic;

namespace LevelGeneration {
    public static class RandomExtensions {
        // Включая обе границы
        public static int Range(this Random random, int min, int max) => random.Next(min, max + 1);

        public static bool Chance(this Random random, float probability) => random.NextDouble() < probability;

        public static T Pick<T>(this Random random, IReadOnlyList<T> items) => items[random.Next(items.Count)];
    }
}
