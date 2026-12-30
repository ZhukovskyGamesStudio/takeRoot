using System.Collections.Generic;

namespace Survival {
    // Соседи: кому компания, кому обуза
    public class NeighbourThoughts : IThoughtSource {
        private const int Crowd = 3;

        private readonly Neighbourhood _neighbourhood;
        private readonly ITraitService _traits;

        public NeighbourThoughts(Neighbourhood neighbourhood, ITraitService traits) {
            _neighbourhood = neighbourhood;
            _traits = traits;
        }

        public void Collect(AI.Settler settler, List<Thought> thoughts) {
            int near = 0, kin = 0;
            bool hasFunny = false;
            foreach (AI.Settler other in _neighbourhood.GetNear(settler)) {
                near++;
                kin += other.Race == settler.Race ? 1 : 0;
                hasFunny |= _traits.Has(other, SettlerTrait.Companionable);
            }

            if (_traits.Has(settler, SettlerTrait.Loner)) {
                if (near == 0) {
                    thoughts.Add(new Thought("наконец-то тишина", 6f));
                } else if (near >= Crowd) {
                    thoughts.Add(new Thought("слишком много соседей", -8f, "Одиночке нужна своя комната или тихий угол двора."));
                }

                return;
            }

            if (_traits.Has(settler, SettlerTrait.Companionable)) {
                thoughts.Add(near > 0 ? new Thought("в хорошей компании", 5f) : new Thought("не с кем поболтать", -6f, "Поселите рядом с другими."));
            } else if (kin > 0 && settler.Race == Race.Plants) {
                thoughts.Add(new Thought("рядом свои", 3f));
            }

            if (hasFunny) {
                thoughts.Add(new Thought("весёлый сосед", 4f));
            }
        }
    }
}
