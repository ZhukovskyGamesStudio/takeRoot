using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Собирает карту из готовых кусков города: выбранные кварталы, улицы вокруг них и перекрёстки. Общая улица двух кварталов берётся один раз
    public class DistrictGenerator {
        private readonly CityPlan _city;
        private readonly PieceStore _store;

        public DistrictGenerator(CityPlan city, PieceStore store) {
            _city = city;
            _store = store;
        }

        public DistrictPlan Generate(IEnumerable<int> blocks) {
            List<CityPiece> chosen = blocks.Distinct().OrderBy(n => n).Select(_store.Pieces.Get).ToList(), pieces = _store.Pieces.GetAround(chosen);
            RectInt window = pieces.Aggregate(default(RectInt), (sum, p) => CityPieces.Join(sum, p.Bounds));
            DistrictPlan plan = new() { Area = new RectInt(Vector2Int.zero, window.size), Origin = window.position };
            plan.SetOwners(_store.Pieces.Draw(window), pieces.Select(p => p.Number), new int[0]);
            new RoadsPlanner(plan).AddAll(_city);
            PlanCopier copier = new(plan);
            foreach (CityPiece piece in pieces) {
                copier.Add(_store.Get(piece));
            }

            new NetworkJoiner(plan, plan.ToLocal(_city.Center)).JoinAll();
            plan.CloseUnknown();
            Vector2 center = plan.ToLocal(chosen[0].Block.Center);
            plan.StartHouse = plan.Houses.Where(h => h.Plan.IsPrivate || h.Plan.IsApartments).OrderBy(h => (h.Area.center - center).sqrMagnitude).FirstOrDefault();
            return plan;
        }
    }
}
