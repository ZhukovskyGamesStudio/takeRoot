using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Стояки и лежаки канализации в санузлах и на кухнях
    public static class DrainPipesView {
        public static void Create(HousePlan plan, Vector2Int position, Transform root, LevelGenerationConfig config, bool isOld) {
            PipesView.Create("DrainPipes", plan, DrainPipes.Find(plan).Select(p => (p, GetLook(p, isOld))), position, root, config, true);
        }

        // В старых домах чугун закрашен вместе со стеной, в новых серый пластик
        public static PipeLook GetLook(BasementPipe pipe, bool isOld) {
            bool isThin = pipe.Thickness == PipeThickness.Thin;
            return isOld ? isThin ? PipeLook.PaintedIronThin : PipeLook.PaintedIron : isThin ? PipeLook.SewerThin : PipeLook.Sewer;
        }
    }
}
