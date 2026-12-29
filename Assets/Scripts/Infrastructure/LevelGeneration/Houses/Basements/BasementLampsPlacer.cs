using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Окон в подвале нет: светильники по всем комнатам. Дальняя стена прохода занята трубами, там свет только под потолком
    public class BasementLampsPlacer {
        // Одна лампа освещает кусок комнаты примерно такого размера
        private const float LitSize = 11f;

        private readonly HousePlan _plan;
        private readonly WallSpace _space;

        public BasementLampsPlacer(HousePlan plan) {
            _plan = plan;
            _space = new WallSpace(plan);
        }

        public void PlaceAll() {
            foreach (RoomPlan room in _plan.Rooms.Where(r => r.Type != RoomType.LiftShaft)) {
                RectInt bounds = room.Bounds;
                int columns = Mathf.CeilToInt(bounds.width / LitSize), rows = Mathf.CeilToInt(bounds.height / LitSize);
                for (int x = 0; x < columns; x++) {
                    float center = bounds.xMin + (x + 0.5f) * bounds.width / columns - 0.5f;
                    for (int y = 0; y < rows; y++) {
                        Hang(room, new Vector2(center, bounds.yMin + (y + 0.5f) * bounds.height / rows - 0.5f));
                    }

                    HangOnWall(room, center);
                }
            }
        }

        private void Hang(RoomPlan room, Vector2 position) {
            _plan.CeilingLamps.Add(room.Cells.OrderBy(c => (c - position).sqrMagnitude).ThenBy(c => c.x).ThenBy(c => c.y).First());
        }

        private void HangOnWall(RoomPlan room, float x) {
            List<Vector2Int> places = _space.GetVisibleWalls(room).Where(w => !IsForPipes(w) && _space.IsFree(room, WallItemType.BasementLamp, w)).ToList();
            if (places.Count > 0) {
                Vector2Int place = places.OrderBy(p => Mathf.Abs(p.x - x)).ThenBy(p => p.x).ThenByDescending(p => p.y).First();
                _plan.WallItems.Add(new WallItemPlan { Type = WallItemType.BasementLamp, Position = place });
            }
        }

        private bool IsForPipes(Vector2Int wall) => _plan.Mains.Contains(wall + Vector2Int.down);
    }
}