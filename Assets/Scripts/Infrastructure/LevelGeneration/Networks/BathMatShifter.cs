using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Коврик у ванны ложился под трубу вдоль боковой стены, и его край срезало. Отодвигает рисунок так, чтобы было видно обе бахромы
    public static class BathMatShifter {
        private const float Pixel = 1f / 32f, HalfCell = 0.5f;

        // Рисунок коврика от левого нижнего угла его клетки
        private const float Width = 62f * Pixel, Height = 31f * Pixel;

        // От оси трубы до края раструба и до края чашки в полу, и просвет до коврика
        private const float Socket = 5f * Pixel, Cup = 7f * Pixel, Gap = 1f * Pixel;

        public static void Shift(HousePlan plan) {
            List<FurniturePlan> mats = plan.Furniture.Where(f => f.Type == FurnitureType.BathMat).ToList();
            if (mats.Count == 0) {
                return;
            }

            List<BasementPipe> pipes = DrainPipes.Find(plan);
            foreach (FurniturePlan mat in mats) {
                mat.Shift = GetShift(plan, mat, pipes);
            }
        }

        private static float GetShift(HousePlan plan, FurniturePlan mat, List<BasementPipe> pipes) {
            Rect drawn = new(mat.Position.x - HalfCell, mat.Position.y - HalfCell, Width, Height);
            float shift = 0f;
            foreach (Rect pipe in pipes.SelectMany(p => GetSideParts(plan, plan.GetRoom(mat.Position), p)).Where(p => p.Overlaps(drawn))) {
                float side = pipe.center.x < drawn.center.x ? pipe.xMax + Gap - drawn.xMin : pipe.xMin - Gap - drawn.xMax;
                shift = Mathf.Abs(side) > Mathf.Abs(shift) ? side : shift;
            }

            // Другим краем он не должен залезть под мебель или в стену
            Vector2Int next = mat.Position + (shift > 0f ? Vector2Int.right * mat.Footprint.width : Vector2Int.left);
            bool isFree = plan.GetRoom(next) == plan.GetRoom(mat.Position) && !plan.Furniture.Any(f => f != mat && f.Footprint.Contains(next));
            return isFree ? shift : 0f;
        }

        // Сколько места на экране занимают куски вдоль боковой стены и стояки этой комнаты. Чужие срезаны вместе со своей стеной
        private static IEnumerable<Rect> GetSideParts(HousePlan plan, RoomPlan room, BasementPipe pipe) {
            for (int i = 1; i < pipe.Way.Length; i++) {
                Vector3 from = pipe.Way[i - 1], to = pipe.Way[i];
                if (Mathf.Abs(from.x - to.x) > Pixel || plan.GetRoom(Vector2Int.RoundToInt((from + to) / 2f)) != room) {
                    continue;
                }

                bool isInFloor = i == 1 && pipe.Start == PipeEnd.Floor || i == pipe.Way.Length - 1 && pipe.End == PipeEnd.Floor;
                float half = isInFloor ? Cup : Socket, low = Mathf.Min(from.y + from.z, to.y + to.z), high = Mathf.Max(from.y + from.z, to.y + to.z);
                yield return Rect.MinMaxRect(from.x - half, low - half, from.x + half, high + half);
            }
        }
    }
}