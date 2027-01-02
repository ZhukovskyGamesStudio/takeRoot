using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    // Улица от перекрёстка до перекрёстка или сам перекрёсток: всё, что стоит от одной задней кромки тротуара до другой
    public class StreetGenerator {
        private readonly CityPlan _city;
        private readonly CityPieces _pieces;
        private readonly CityPiece _piece;
        private readonly DistrictPlan _plan;
        private readonly StreetNeeds _needs;
        private readonly Random _random;

        public StreetGenerator(CityPlan city, CityPieces pieces, CityPiece piece, DistrictPlan plan, StreetNeeds needs, Random random) {
            _city = city;
            _pieces = pieces;
            _piece = piece;
            _plan = plan;
            _needs = needs;
            _random = random;
        }

        public void Generate() {
            bool isStreet = _piece.Kind == PieceKind.Street;
            RoadsidePlanner roadside = new(_random, _plan);
            ParkingPlanner parking = new(_plan, _random.Next());
            if (isStreet) {
                AddStops(roadside);
                if (_plan.Roads.Find(r => r.Street == _piece.Street) is { HasSidewalks: true } road) {
                    new ZebraPlanner(_plan).AddLonely(road);
                }
            } else {
                new ZebraPlanner(_plan).PlanCrossings();
                new CrossroadPlanner(_plan).PlanAll();
            }

            roadside.AddSigns();
            roadside.AddPavementBins();
            if (isStreet) {
                parking.PlanStreets();
                parking.AddCars();
            }

            new RuralWalkPlanner(_plan).PlanAll();
            LampPlanner lamps = new(_random, _plan);
            if (isStreet) {
                lamps.AddAlongRoads(FurnitureType.PowerPole, LampPlanner.PoleDistance, 1, r => PowerLinePlanner.HasPoles(_plan, r));
            }

            lamps.AddAlongRoads(FurnitureType.Lamppost, LampPlanner.LampDistance, -1, r => r.HasSidewalks);
            new TreePlanner(_random, _plan, _ => false).PlanStreet();
            _plan.RemoveObjects(_plan.IsPoleBehindRoof);
            new StreetNetworkPlanner(_plan, _piece, _needs).PlanAll();
        }

        // Остановки и ларьки города достаются ближайшей улице с разметкой
        private void AddStops(RoadsidePlanner roadside) {
            foreach (CityBuilding stop in _city.Buildings.Where(b => b.Kind is BuildingKind.BusStop or BuildingKind.Kiosk).OrderBy(b => b.Kind != BuildingKind.BusStop)) {
                if (_pieces.FindStreet(stop.Area.center, s => StreetProfile.Create(s.Street).HasMarking) != _piece) {
                    continue;
                }

                if (stop.Kind == BuildingKind.BusStop) {
                    roadside.AddBusStop(_plan.ToLocal(stop.Area.center));
                } else {
                    roadside.AddKiosk(_plan.ToLocal(stop.Area.center));
                }
            }
        }
    }
}
