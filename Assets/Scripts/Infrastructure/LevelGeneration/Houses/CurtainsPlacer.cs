using System.Collections.Generic;
using Random = System.Random;

namespace LevelGeneration {
    // Шторы вешают в комнатах, где живут и спят. Видно их только изнутри
    public class CurtainsPlacer {
        private const float CurtainsChance = 0.85f;

        // Днём люди шторы раздвигают, но в спальне об этом могли и забыть
        private const float ClosedInBedroomChance = 0.25f;

        private static readonly HashSet<RoomType> RoomsWithCurtains = new() { RoomType.LivingRoom, RoomType.Bedroom, RoomType.Study, RoomType.Playroom, RoomType.Dormitory, RoomType.MusicHall };

        private readonly Random _random;

        public CurtainsPlacer(Random random) {
            _random = random;
        }

        public void HangAll(HousePlan plan) {
            foreach (RoomPlan room in plan.Rooms) {
                if (!RoomsWithCurtains.Contains(room.Type) || !room.Household.IsLivedIn() || !_random.Chance(CurtainsChance)) {
                    continue;
                }

                // В одной комнате все шторы одинаковые
                bool isClosed = room.Type == RoomType.Bedroom && _random.Chance(ClosedInBedroomChance);
                foreach (WindowPlan window in plan.Windows) {
                    if (!window.IsSeenFromOutside && room.Cells.Contains(window.Position + UnityEngine.Vector2Int.down)) {
                        window.Curtains = isClosed ? CurtainsType.Closed : CurtainsType.Open;
                    }
                }
            }
        }
    }
}
