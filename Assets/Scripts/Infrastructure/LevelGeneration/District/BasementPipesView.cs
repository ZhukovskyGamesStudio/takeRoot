using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Открытые трубы и кабели подвала
    public static class BasementPipesView {
        // plan — сам подвал или дом над ним, position — где на карте стоит этаж подвала
        public static void Create(HousePlan plan, Vector2Int position, Transform root, LevelGenerationConfig config) {
            HousePlan basement = plan.IsBasement ? plan : plan.Basement;
            if (basement == null) {
                return;
            }

            // В девятиэтажках канализация пластиковая, в домах постарше чугунная
            bool isOld = basement.IsApartments && !basement.IsTall;
            PipesView.Create("BasementPipes", basement, basement.Pipes.Where(p => !p.IsBuried).Select(p => (p, PipeSheet.GetLook(p, isOld))), position, root, config);
        }
    }
}
