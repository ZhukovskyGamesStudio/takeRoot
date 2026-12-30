using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Все сети внутри дома. Зовут, когда на всех этажах уже стоит мебель и всё развешано
    public static class HouseNetworksPlanner {
        private const int MaxStoreysWithGas = 5;

        // house — первый этаж, остальные в его Upper
        public static void PlanAll(HousePlan house) {
            int storeys = house.AllStoreys.Count();
            foreach (HousePlan plan in house.AllStoreys) {
                // Выше пяти этажей готовят на электричестве
                plan.HasGas = house.IsPrivate || house.IsApartments && storeys <= MaxStoreysWithGas;
            }

            BuildingPowerPlanner.Plan(house);
            BuildingWaterPlanner.Plan(house);
            BuildingHeatPlanner.Plan(house);
            BuildingDrainPlanner.Plan(house);
            BuildingGasPlanner.Plan(house);
            BuildingTelecomPlanner.Plan(house);
            if (house.Basement != null) {
                BasementNetworksPlanner.Plan(house);
            }

            foreach (HousePlan plan in house.AllStoreys) {
                BathMatShifter.Shift(plan);
            }
        }

        // Временный ввод посередине передней стены, пока у сети нет своего планировщика
        public static void AddDraftInlet(HousePlan house, NetworkKind kind) {
            if (house.Inlets.Any(i => i.Kind == kind)) {
                return;
            }

            List<Vector2Int> places = house.Walls.Where(w => w.y == house.Walls.Min(c => c.y) && !house.Inlets.Any(i => i.Position == w)).ToList();
            float middle = house.Size.x / 2f + (int)kind * 2;
            house.Inlets.Add(new HouseInlet { Kind = kind, Side = Side.South, Position = places.OrderBy(w => Mathf.Abs(w.x - middle)).ThenBy(w => w.x).First() });
        }
    }
}
