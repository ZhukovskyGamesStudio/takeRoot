using System.Collections.Generic;

namespace Survival {
    // Вода и ток, сон, уход
    public class NeedThoughts : IThoughtSource {
        private const float Desperate = 0.1f;

        public void Collect(AI.Settler settler, List<Thought> thoughts) {
            Settler_Needs needs = settler.Data.needs.Value;
            bool isPlant = settler.Race == Race.Plants;
            if (needs.SatietyData.Percentage < Desperate) {
                thoughts.Add(new Thought(isPlant ? "засыхает без воды" : "заряд почти на нуле", -20f));
            } else if (needs.SatietyData.LowSatiety) {
                thoughts.Add(new Thought(isPlant ? "хочет пить" : "садится заряд", -8f));
            }

            if (needs.CareData.Percentage < Desperate) {
                thoughts.Add(new Thought(isPlant ? "завядшие листья" : "разболтались гайки", -14f));
            } else if (needs.CareData.LowCare) {
                thoughts.Add(new Thought("давно без ухода", -7f));
            }

            if (needs.Energy.IsCriticalTired) {
                thoughts.Add(new Thought("валится с ног", -12f));
            } else if (needs.Energy.IsTired && !needs.Energy.isSleeping) {
                thoughts.Add(new Thought("клонит в сон", -5f));
            }
        }
    }
}
