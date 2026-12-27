using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    // Там, где темно и днём, горит свет: в подъезде дежурный, в квартире у тех, кто не выключил, в магазине рядами
    public class CeilingLampsPlacer {
        private const float HallChance = 0.8f, BathroomChance = 0.25f, StairwellChance = 0.95f;

        // Одна лампа освещает кусок комнаты примерно такого размера
        private const float LitSize = 11f;

        private readonly HousePlan _plan;
        private readonly Random _random;

        public CeilingLampsPlacer(HousePlan plan, Random random) {
            _plan = plan;
            _random = random;
        }

        public void PlaceAll() {
            foreach (RoomPlan room in _plan.Rooms.Where(r => _random.Chance(GetChance(r)))) {
                if (IsShopRoom(room)) {
                    HangRows(room);
                } else if (!HasWindow(room)) {
                    Hang(room, new Vector2((float)room.Cells.Average(c => c.x), (float)room.Cells.Average(c => c.y)));
                }
            }
        }

        private void HangRows(RoomPlan room) {
            RectInt bounds = room.Bounds;
            int columns = Mathf.CeilToInt(bounds.width / LitSize), rows = Mathf.CeilToInt(bounds.height / LitSize);
            for (int y = 0; y < rows; y++) {
                for (int x = 0; x < columns; x++) {
                    Hang(room, bounds.min + new Vector2((x + 0.5f) * bounds.width / columns, (y + 0.5f) * bounds.height / rows) - Vector2.one * 0.5f);
                }
            }
        }

        private void Hang(RoomPlan room, Vector2 position) {
            _plan.CeilingLamps.Add(room.Cells.OrderBy(c => (c - position).sqrMagnitude).ThenBy(c => c.x).ThenBy(c => c.y).First());
        }

        private static bool IsShopRoom(RoomPlan room) => room.Type is RoomType.Shop or RoomType.Storeroom or RoomType.StaffRoom;

        private static float GetChance(RoomPlan room) {
            return room.Type switch {
                _ when IsShopRoom(room) => 1f,
                RoomType.Bathroom or RoomType.Toilet when room.Household.IsLivedIn() => BathroomChance,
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
