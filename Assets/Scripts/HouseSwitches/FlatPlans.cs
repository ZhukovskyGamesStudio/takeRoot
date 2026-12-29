using System.Collections.Generic;
using System.Linq;
using LevelGeneration;

// Проводка и трубы этажа по хозяевам. Где хозяин один, планировщики их не делят, и всё под номером 0
public static class FlatPlans {
    public static IEnumerable<KeyValuePair<int, WiringPlan>> Get(WiringPlan plan) => plan.Flats.Count > 0 ? plan.Flats : Single(plan);

    public static IEnumerable<KeyValuePair<int, PlumbingPlan>> Get(PlumbingPlan plan) => plan.Flats.Count > 0 ? plan.Flats : Single(plan);

    private static IEnumerable<KeyValuePair<int, T>> Single<T>(T plan) => Enumerable.Repeat(new KeyValuePair<int, T>(0, plan), 1);
}
