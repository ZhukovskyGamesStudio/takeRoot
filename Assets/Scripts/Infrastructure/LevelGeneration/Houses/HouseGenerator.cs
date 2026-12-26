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
            for (int i = 0; i < MaxAttempts; i++) {
                HousePlan plan = _layout.Generate(scheme, isStreetOnNorth);
                if (_furnisher.TryFurnish(plan) && (plan.Upper == null || _furnisher.TryFurnish(plan.Upper))) {
                    plan.Scheme = scheme;
                    Decorate(plan);
                    if (plan.Upper != null) {
                        Decorate(plan.Upper);
                    }

                    return plan;
                }
            }

            throw new System.InvalidOperationException($"No furnished house for scheme {scheme}");
        }

        private void Decorate(HousePlan plan) {
            new WindowPlacer(plan).PlaceAll();
            new CurtainsPlacer(_random).HangAll(plan);
            new WallItemsPlacer(plan, _random).HangAll();
        }
    }
}
