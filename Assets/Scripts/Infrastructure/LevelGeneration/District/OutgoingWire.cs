using UnityEngine;

namespace LevelGeneration {
    // Провод от последнего столба за край карты. Нарисован он выше земли, поэтому внизу карты его мало довести до края по земле
    public static class OutgoingWire {
        private const int MaxSpans = 3, Steps = 200, Refinements = 10;

        // step — провод до следующего столба, которого уже нет, height — на какой высоте провод висит
        public static void Add(DistrictPlan plan, FurniturePlan pole, Vector2 from, Vector2 step, float height, float sag) {
            for (int i = 0; i < MaxSpans; i++) {
                StreetLine line = new() { From = from, To = from + step, Sag = sag, FromHeight = height, ToHeight = height, FromPole = i == 0 ? pole : null };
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
                float outside = i / (float)Steps, inside = (i - 1) / (float)Steps;
                if (IsVisible(outside)) {
                    continue;
                }

                // Ровно по краю земли, иначе за ним торчат обрывки разной длины
                for (int k = 0; k < Refinements; k++) {
                    float middle = (inside + outside) / 2f;
                    (inside, outside) = IsVisible(middle) ? (middle, outside) : (inside, middle);
                }

                return inside;
            }

            return 1f;

            bool IsVisible(float part) {
                Vector2 ground = Vector2.Lerp(line.From, line.To, part) + Vector2.down * height;
                return area.Contains(Vector2Int.RoundToInt(ground)) || area.Contains(Vector2Int.RoundToInt(line.GetPoint(part)));
            }
        }
    }
}
