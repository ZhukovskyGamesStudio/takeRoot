using System.Collections.Generic;
using System.Linq;
using Random = System.Random;

namespace LevelGeneration {
    // Готовый дом: планировка с мебелью. Неудачные варианты отбрасываются, а не чинятся
    public class HouseGenerator {
        private const int MaxAttempts = 200;

        private readonly Random _random;
        private readonly HouseLayoutGenerator _layout;
        private readonly HouseFurnisher _furnisher;

        public HouseGenerator(Random random) {
            _random = random;
            _layout = new HouseLayoutGenerator(random);
            _furnisher = new HouseFurnisher(random);
        }

        public HousePlan Generate(HouseScheme scheme, bool isStreetOnNorth) {
            Household household = Households.PickForHouse(_random);
            for (int i = 0; i < MaxAttempts; i++) {
                HousePlan plan = _layout.Generate(scheme, isStreetOnNorth);
                SetHousehold(plan, household);
                if (_furnisher.TryFurnish(plan) && (plan.Upper == null || _furnisher.TryFurnish(plan.Upper))) {
                    plan.Scheme = scheme;
                    BasementGenerator.TryAdd(plan);
                    Decorate(plan, isStreetOnNorth);

                    return plan;
                }
            }

            throw new System.InvalidOperationException($"No furnished house for scheme {scheme}");
        }

        private static void SetHousehold(HousePlan house, Household household) {
            foreach (HousePlan plan in house.AllStoreys) {
                plan.Household = household;
                plan.Rooms.ForEach(r => r.Household = household);
            }
        }

        private void Decorate(HousePlan house, bool isStreetOnNorth) {
            List<WiringPlanner> wiring = house.AllStoreys.Select(p => new WiringPlanner(p, isStreetOnNorth, p != house)).ToList();
            List<PlumbingPlanner> plumbing = house.AllStoreys.Select(p => new PlumbingPlanner(p)).ToList();
            foreach (HousePlan plan in house.AllStoreys) {
                new WindowPlacer(plan).PlaceAll();
                new CurtainsPlacer(_random).HangAll(plan);
                if (plan == house) {
                    wiring[0].HangPanel();
                    plumbing[0].HangBoiler();
                }

                new WallItemsPlacer(plan, _random).HangAll();
                new CeilingLampsPlacer(plan, _random).PlaceAll();
            }

            wiring.ForEach(w => w.PlanWires());
            if (house.Upper != null) {
                WiringPlanner.AddRiser(house, house.Upper);
            }

            wiring.ForEach(w => w.ConnectAll());
            plumbing.ForEach(p => p.PlanTaps());
            if (house.Upper != null) {
                PlumbingPlanner.AddRiser(house, house.Upper);
            }

            plumbing[0].PlaceMeter();
            plumbing.ForEach(p => p.ConnectAll());
            HouseNetworksPlanner.PlanAll(house);
        }
    }
}
