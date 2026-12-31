using System.Collections.Generic;

namespace Survival {
    // Вода и ток, сон, уход
    public class NeedThoughts : IThoughtSource {
        private const float Desperate = 0.1f;

        public void Collect(AI.Settler settler, List<Thought> thoughts) {
            Settler_Needs needs = settler.Data.needs.Value;
            bool isPlant = settler.Race == Race.Plants;
            if (needs.SatietyData.Percentage < Desperate) {
                thoughts.Add(new Thought(isPlant ? "засыхает без воды" : "заряд почти на нуле", -20f, GetFoodHint(isPlant)));
            } else if (needs.SatietyData.LowSatiety) {
                thoughts.Add(new Thought(isPlant ? "хочет пить" : "садится заряд", -8f, GetFoodHint(isPlant)));
            }

            if (needs.CareData.Percentage < Desperate) {
                thoughts.Add(new Thought(isPlant ? "завядшие листья" : "разболтались гайки", -14f, CareHint));
            } else if (needs.CareData.LowCare) {
                thoughts.Add(new Thought("давно без ухода", -7f, CareHint));
            }

            if (needs.Energy.IsCriticalTired) {
                thoughts.Add(new Thought("валится с ног", -12f, GetSleepHint(settler.Race)));
            } else if (needs.Energy.IsTired && !needs.Energy.isSleeping) {
                thoughts.Add(new Thought("клонит в сон", -5f, GetSleepHint(settler.Race)));
            }
        }

        private const string CareHint = "Постройте станцию ухода: за растениями ухаживают роботы, а за роботами растения.";

        private static string GetSleepHint(Race race) {
            IReadOnlyList<Bed> beds = ActiveObjects<Bed>.All;
            for (int i = 0; i < beds.Count; i++) {
                if (beds[i].Race == race && beds[i].IsFree) {
                    return "Свободная постель есть, не занимайте делами.";
                }
            }

            return "Поставьте ещё одну постель.";
        }

        private static string GetFoodHint(bool isPlant) => isPlant ? "Наполните кулер или поставьте ещё один." : "Нужна розетка с током или заряженная батарея.";
    }
}
