using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Краны приборов: какому нужна вода и в какой стене к нему подходят трубы
    public static class Taps {
        // Кран ставят на стене не дальше этого от прибора
        private const int MaxToWall = 3;

        // Где у прибора смеситель, снято с рисунков. Кран ставят на ближней к нему стене
        public static PipePoint Get(HousePlan plan, FurniturePlan device) {
            Vector2 mixer;
            int height = 1;
            bool hasHot = true;
            switch (device.Type) {
                case FurnitureType.Kitchen:
                    mixer = new Vector2(2.75f, 3.45f);
                    break;
                case FurnitureType.Bath:
                    mixer = new Vector2(0.12f, 1.2f);
                    break;
                case FurnitureType.Shower:
                    mixer = new Vector2(1.22f, 2.95f);
                    break;
                case FurnitureType.Sink:
                    mixer = new Vector2(0.12f, 2f);
                    break;
                case FurnitureType.Toilet:
                    (mixer, height, hasHot) = (new Vector2(0.2f, 0.9f), 0, false);
                    break;
                case FurnitureType.WashingMachine:
                    (mixer, hasHot) = (new Vector2(0.5f, 2.4f), false);
                    break;
                default:
                    return null;
            }

            RectInt place = device.Footprint;
            if (device.IsMirrored) {
                mixer.x = place.width - mixer.x;
            }

            Vector2Int cell = new(place.xMin + Mathf.FloorToInt(mixer.x), place.yMax - 1);
            Vector2Int side = device.IsMirrored ? Vector2Int.right : Vector2Int.left;
            Vector2Int[] directions = device.Type switch {
                // Смеситель на торце: если за ним стена, трубы в ней
                FurnitureType.Bath => new[] { side, device.Wall == Side.South ? Vector2Int.down : Vector2Int.up },
                FurnitureType.Sink or FurnitureType.Toilet => new[] { side },
                _ => new[] { Vector2Int.up }
            };
            if (device.Type == FurnitureType.Bath) {
                cell.y = place.yMin;
            }

            if (device.Type == FurnitureType.Shower) {
                // Рядом со смесителем, а не за ним: иначе шланги ложатся на трубы
                cell -= side;
            }

            // У торца ванны стена только вплотную, иначе труба вышла бы посреди комнаты
            Vector2Int? wall = directions.Select((d, i) => FindWall(plan, cell, d, directions.Length > 1 && i == 0 ? 1 : MaxToWall)).FirstOrDefault(w => w != null);
            if (wall == null) {
                return null;
            }

            // К борту ванны от задней стены вода подходит понизу
            if (device.Type == FurnitureType.Bath && wall.Value.y >= place.yMax) {
                height = 0;
            }

            // В боковой стене подъём сливается с магистралью: кран стоит прямо на ней, иначе под ним висит хвост трубы
            Vector2Int above = wall.Value + Vector2Int.up * height;
            if (device.Type == FurnitureType.Bath && wall.Value.y == cell.y) {
                height = 0;
            } else if (height > 0 && !IsInHorizontalWall(plan, wall.Value) && plan.Walls.Contains(above)) {
                (wall, height) = (above, 0);
            }

            return new PipePoint { Type = PipePointType.Tap, Position = wall.Value, Height = height, HasHot = hasHot, Device = device, Mixer = device.Position + mixer - Vector2.one / 2f };
        }

        private static Vector2Int? FindWall(HousePlan plan, Vector2Int cell, Vector2Int direction, int distance) {
            for (int i = 1; i <= distance; i++) {
                if (plan.Walls.Contains(cell + direction * i)) {
                    return cell + direction * i;
                }
            }

            return null;
        }

        public static bool IsInHorizontalWall(HousePlan plan, Vector2Int wall) {
            return plan.Walls.Contains(wall + Vector2Int.left) && plan.Walls.Contains(wall + Vector2Int.right) && !plan.Walls.Contains(wall + Vector2Int.up) && !plan.Walls.Contains(wall + Vector2Int.down);
        }
    }
}
