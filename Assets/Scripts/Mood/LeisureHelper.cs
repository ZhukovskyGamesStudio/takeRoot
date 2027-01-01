using UnityEngine;

namespace Survival {
    public static class LeisureHelper {
        public static bool Suits(this ILeisurePlace place, AI.Settler settler) {
            return place.IsWorking && (place.Races & (settler.Race == Race.Plants ? RaceFlags.Plants : RaceFlags.Robots)) != 0;
        }

        // Рядом, в той же комнате и не спит
        public static bool IsEnjoying(AI.Settler settler, ILeisurePlace place, IRoomService rooms) {
            Vector2Int cell = settler.PosOnGrid;
            return place.Suits(settler) && !settler.Data.needs.Value.Energy.isSleeping &&
                   (place.Cell - cell).sqrMagnitude <= place.Radius * place.Radius && rooms.Get(place.Cell) == rooms.Get(cell);
        }
    }
}
