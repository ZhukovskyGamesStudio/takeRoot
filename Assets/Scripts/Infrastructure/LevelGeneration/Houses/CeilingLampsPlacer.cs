using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    // Там, где нет окон, свет горит и днём: в подъезде дежурный, в прихожих у тех, кто не выключил
    public class CeilingLampsPlacer {
        private const float HallChance = 0.65f, StairwellChance = 0.9f;

        private readonly HousePlan _plan;
        private readonly Random _random;

        public CeilingLampsPlacer(HousePlan plan, Random random) {
            _plan = plan;
            _random = random;
        }

        public void PlaceAll() {
            foreach (RoomPlan room in _plan.Rooms.Where(r => _random.Chance(GetChance(r)) && !HasWindow(r))) {
                Vector2 center = new((float)room.Cells.Average(c => c.x), (float)room.Cells.Average(c => c.y));
                _plan.CeilingLamps.Add(room.Cells.OrderBy(c => (c - center).sqrMagnitude).ThenBy(c => c.x).ThenBy(c => c.y).First());
            }
        }

        private static float GetChance(RoomPlan room) {
            return room.Type switch {
                RoomType.Stairwell or RoomType.Tambour => StairwellChance,
                RoomType.Hall or RoomType.Landing when room.Household.IsLivedIn() => HallChance,
                _ => 0f
            };
        }

        private bool HasWindow(RoomPlan room) {
            return _plan.Windows.Any(w => room.Cells.Contains(w.Position + Vector2Int.down) || room.Cells.Contains(w.Position + Vector2Int.up));
        }
    }
}
