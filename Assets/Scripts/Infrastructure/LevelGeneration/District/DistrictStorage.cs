using System.Linq;
using System.Threading.Tasks;

namespace LevelGeneration {
    // Выбранные кварталы с улицами вокруг считаются в фоне, пока грузится игровая сцена
    public static class DistrictStorage {
        private static readonly object Gate = new();
        private static Request _request;
        private static (int seed, PieceStore store) _pieces;

        // Одни и те же кварталы просят дважды: при выборе на карте и при входе
        public static void Prepare(int seed, int[] blocks) {
            if (_request != null && _request.IsFor(seed, blocks)) {
                return;
            }

            Request request = _request = new Request { Seed = seed, Blocks = blocks };
            request.Preparing = Task.Run(() => {
                // Выбрали несколько кварталов подряд: считается по одному, а от которого уже ушли — не считается
                lock (Gate) {
                    return _request == request ? Create(seed, blocks) : null;
                }
            });
        }

        // Расчёт закончен, Take ждать не будет
        public static bool IsPrepared(int seed, int[] blocks) => _request != null && _request.IsFor(seed, blocks) && _request.Preparing.IsCompleted;

        // Ждёт, если расчёт ещё идёт. План отдаётся один раз: игра его дополняет
        public static PreparedDistrict Take(int seed, int[] blocks) {
            Prepare(seed, blocks);
            PreparedDistrict district = _request.Preparing.GetAwaiter().GetResult();
            _request = null;
            return district;
        }

        private static PreparedDistrict Create(int seed, int[] blocks) {
            CityPlan city = CityStorage.Get(seed);
            // Готовые улицы остаются: соседний квартал на них и встанет
            if (_pieces.store == null || _pieces.seed != seed) {
                _pieces = (seed, new PieceStore(city, seed));
            }

            DistrictPlan plan = new DistrictGenerator(city, _pieces.store).Generate(blocks);
            RoadPainter roads = new(plan);
            GrassPainter grass = new(plan, seed);
            // План готов и больше не меняется, а друг от друга они не зависят
            Parallel.Invoke(roads.Prepare, grass.Prepare);
            return new PreparedDistrict { Plan = plan, Roads = roads, Grass = grass };
        }

        private class Request {
            public int Seed;
            public int[] Blocks;
            public Task<PreparedDistrict> Preparing;

            public bool IsFor(int seed, int[] blocks) => Seed == seed && Blocks.SequenceEqual(blocks) && !Preparing.IsFaulted;
        }
    }

    public class PreparedDistrict {
        public DistrictPlan Plan;
        public RoadPainter Roads;
        public GrassPainter Grass;
    }
}
