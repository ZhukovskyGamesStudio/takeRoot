using System.Threading.Tasks;
using UnityEngine;

namespace LevelGeneration {
    // Клетка города считается в фоне, пока грузится игровая сцена
    public static class DistrictStorage {
        private static readonly object Gate = new();
        private static Request _request;

        // Одну и ту же клетку просят дважды: при выборе на карте и при входе
        public static void Prepare(int seed, Vector2Int cell) {
            if (_request != null && _request.IsFor(seed, cell)) {
                return;
            }

            Request request = _request = new Request { Seed = seed, Cell = cell };
            request.Preparing = Task.Run(() => {
                // Выбрали несколько клеток подряд: считается по одной, а от которой уже ушли — не считается
                lock (Gate) {
                    return _request == request ? Create(seed, cell) : null;
                }
            });
        }

        // Расчёт закончен, Take ждать не будет
        public static bool IsPrepared(int seed, Vector2Int cell) => _request != null && _request.IsFor(seed, cell) && _request.Preparing.IsCompleted;

        // Ждёт, если расчёт ещё идёт. План отдаётся один раз: игра его дополняет
        public static PreparedDistrict Take(int seed, Vector2Int cell) {
            Prepare(seed, cell);
            PreparedDistrict district = _request.Preparing.GetAwaiter().GetResult();
            _request = null;
            return district;
        }

        private static PreparedDistrict Create(int seed, Vector2Int cell) {
            DistrictPlan plan = new DistrictGenerator(CityStorage.Get(seed), cell, seed * 397 ^ cell.x * 1009 ^ cell.y).Generate();
            RoadPainter roads = new(plan);
            GrassPainter grass = new(plan, seed);
            // План готов и больше не меняется, а друг от друга они не зависят
            Parallel.Invoke(roads.Prepare, grass.Prepare);
            return new PreparedDistrict { Plan = plan, Roads = roads, Grass = grass };
        }

        private class Request {
            public int Seed;
            public Vector2Int Cell;
            public Task<PreparedDistrict> Preparing;

            public bool IsFor(int seed, Vector2Int cell) => Seed == seed && Cell == cell && !Preparing.IsFaulted;
        }
    }

    public class PreparedDistrict {
        public DistrictPlan Plan;
        public RoadPainter Roads;
        public GrassPainter Grass;
    }
}
