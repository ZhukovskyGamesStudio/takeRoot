using UnityEngine;

namespace LevelGeneration {
    // Труба под полом, которая приходит точно к патрубку прибора, а не в середину клетки
    public class FloorPipe {
        public NetworkKind Kind;

        // Обратка отопления
        public bool IsReturn;

        // Углы пути в клетках дома, все куски прямые
        public Vector2[] Way;
        public FloorPipeEnd Start, End;
    }

    public enum FloorPipeEnd {
        // Стык с другой трубой
        Joint,

        // Продолжается другой линией
        Open,

        // Фланец на патрубке
        Flange
    }
}
