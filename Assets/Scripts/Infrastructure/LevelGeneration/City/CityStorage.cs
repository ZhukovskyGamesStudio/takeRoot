using System.Threading.Tasks;
using UnityEngine;

namespace LevelGeneration {
    // Город один на все вылазки: его номер запоминается, а сам план собирается заново, это несколько секунд
    public static class CityStorage {
        private const string SeedKey = "CitySeed";
        private const int MaxSeed = 100000;

        private static int _seed = -1;
        private static CityPlan _plan;

        public static int LoadSeed() {
            if (!PlayerPrefs.HasKey(SeedKey)) {
                SaveSeed(GetNewSeed());
            }

            return PlayerPrefs.GetInt(SeedKey);
        }

        public static void SaveSeed(int seed) {
            PlayerPrefs.SetInt(SeedKey, seed);
            PlayerPrefs.Save();
        }

        public static int GetNewSeed() => Random.Range(0, MaxSeed);

        public static CityPlan Get(int seed) {
            if (_plan == null || _seed != seed) {
                _plan = new CityGenerator(seed, true).Generate();
                _seed = seed;
            }

            return _plan;
        }

        public static Task<CityPlan> GetAsync(int seed) => Task.Run(() => Get(seed));
    }
}
