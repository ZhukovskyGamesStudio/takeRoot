using System.Collections.Generic;
using UnityEngine;

namespace Survival {
    // Через что две комнаты обмениваются теплом. Other == null — земля
    public class ClimateLink {
        // Самый плотный занавес всё равно немного пропускает
        private const float Leaking = 0.03f;

        public ClimateLinkKind Kind;
        public Room Room, Other;

        // Тепло и влага через всё это место, пока оно не утеплено
        public float Heat, Moisture;

        // Дверь закрыта: пока цела
        public float ClosedHeat, ClosedMoisture;
        public bool IsClosed;

        // Клетки проёма или окна на карте. У стен и перекрытий пусто
        public IReadOnlyList<Vector2Int> Cells = System.Array.Empty<Vector2Int>();
        public float Insulation;

        private float Passing => Mathf.Max(Leaking, 1f - Insulation);

        public float CurrentHeat => (IsClosed ? ClosedHeat : Heat) * Passing;
        public float CurrentMoisture => (IsClosed ? ClosedMoisture : Moisture) * Passing;
        public Vector2Int? Place => Cells.Count > 0 ? Cells[Cells.Count / 2] : null;
    }

    public enum ClimateLinkKind {
        Wall,
        Window,
        Passage,
        Ceiling,
        Roof,
        Ground,
        Stairs
    }
}
