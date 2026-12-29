using UnityEngine;

namespace LevelGeneration {
    // Провод от последнего столба за край карты. Нарисован он выше земли, поэтому внизу карты его мало довести до края по земле
    public static class OutgoingWire {
        private const int MaxSpans = 3, Steps = 200;

        // step — провод до следующего столба, которого уже нет, height — на какой высоте провод висит
        public static void Add(DistrictPlan plan, Vector2 from, Vector2 step, float height, float sag) {
            for (int i = 0; i < MaxSpans; i++) {
                StreetLine line = new() { From = from, To = from + step, Sag = sag };
                line.Part = GetVisiblePart(plan.Area, line, height);
                if (line.Part > 0f) {
                    plan.PowerLines.Add(line);
                }

                if (line.Part < 1f) {
                    return;
                }

                from = line.To;
            }
        }

        private static float GetVisiblePart(RectInt area, StreetLine line, float height) {
            for (int i = 1; i <= Steps; i++) {
                Vector2 ground = Vector2.Lerp(line.From, line.To, i / (float)Steps) + Vector2.down * height;
                if (!area.Contains(Vector2Int.RoundToInt(ground)) && !area.Contains(Vector2Int.RoundToInt(line.GetPoint(i / (float)Steps)))) {
                    return (i - 1) / (float)Steps;
                }
            }

            return 1f;
        }
    }
}
