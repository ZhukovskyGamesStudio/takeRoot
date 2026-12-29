using UnityEngine;

namespace LevelGeneration {
    // Холодная и горячая вода: ввод, стояки, квартирные краны и приборы
    public static class BuildingWaterPlanner {
        public static void Plan(HousePlan house) {
            if (house.IsPrivate) {
                AddPrivateInlet(house);
            } else if (house.IsApartments) {
                new ApartmentWaterPlanner(house).PlanAll();
            } else if (BuildingPowerPlanner.HasPower(house) && house.Scheme != HouseScheme.Garages) {
                new PublicWaterPlanner(house).PlanAll();
            }
        }

        // Трубы частному дому прокладывает PlumbingPlanner. Водомер бывает внутри дома, к нему от стены идёт труба под полом
        private static void AddPrivateInlet(HousePlan house) {
            if (house.Plumbing == null) {
                return;
            }

            Vector2Int meter = house.Plumbing.Points.Find(p => p.Type == PipePointType.Meter).Position;
            HouseInlet inlet = Inlets.Add(house, NetworkKind.ColdWater, BuildingPowerPlanner.GetStreetSide(house), meter.x);
            UnderFloor.LayComb(house.Plumbing.ColdUnder, false, meter.y, new[] { inlet.Position, meter });
        }
    }
}
