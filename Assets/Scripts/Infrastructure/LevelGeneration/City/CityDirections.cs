using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    // Куда смотрят улицы в каждом месте. Город сложен из кусков разных лет, у каждого своя сетка,
    // а вдоль реки и путей улицы повторяют их изгиб
    public class CityDirections {
        // Круче 22 градусов дорогу и ряд домов уже не собрать из клеток
        private const float MaxTurn = 22f, TypicalTurn = 18f;
        private const float PatchDistance = 620f, PatchBlend = 70f, LineReach = 170f;
        private const float CenterRadius = 500f, CenterTurn = 0.25f;
        private const int Step = 100;

        private readonly float[,] _angles;

        public CityDirections(Random random, RectInt area, Vector2 middle, params List<Vector2>[] curves) {
            // Изгибам в четверть квартала улицы не следуют
            List<Vector2>[] lines = curves.Select(c => c.Where((_, i) => i % 4 == 0).ToList()).ToArray();
            List<(Vector2 center, float angle)> patches = new();
            for (int i = 0; i < 400; i++) {
                Vector2 center = new(random.Range(0f, area.width), random.Range(0f, area.height));
                if (patches.All(p => Vector2.Distance(p.center, center) > PatchDistance)) {
                    float angle = (random.Range(-1f, 1f) + random.Range(-1f, 1f) + random.Range(-1f, 1f)) * TypicalTurn;
                    patches.Add((center, Mathf.Clamp(angle, -MaxTurn, MaxTurn)));
                }
            }

            _angles = new float[area.width / Step + 2, area.height / Step + 2];
            for (int x = 0; x < _angles.GetLength(0); x++) {
                for (int y = 0; y < _angles.GetLength(1); y++) {
                    // Центр построен по линейке: дома там стоят дворами, и косая улица ломала бы их ряды
                    Vector2 point = new Vector2(x, y) * Step;
                    _angles[x, y] = Calculate(point, patches, lines) * Mathf.Lerp(CenterTurn, 1f, Mathf.InverseLerp(CenterRadius, CenterRadius * 2f, Vector2.Distance(point, middle)));
                }
            }
        }

        private static float Calculate(Vector2 point, List<(Vector2 center, float angle)> patches, List<Vector2>[] lines) {
            float nearest = patches.Min(p => Vector2.Distance(p.center, point)), sum = 0f, weights = 0f;
            foreach ((Vector2 center, float angle) in patches) {
                float weight = Mathf.Exp((nearest - Vector2.Distance(center, point)) / PatchBlend);
                sum += angle * weight;
                weights += weight;
            }

            foreach (List<Vector2> line in lines) {
                (float distance, float along) = CityCurve.GetNearest(line, point);
                Vector2 direction = CityCurve.GetPoint(line, along).direction;
                float angle = Mathf.Repeat(Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg + 45f, 90f) - 45f;
                float weight = 3f * Mathf.Exp(-distance / LineReach) * weights;
                sum += Mathf.Clamp(angle, -MaxTurn, MaxTurn) * weight;
                weights += weight;
            }

            return sum / weights;
        }

        // Вдоль — примерно с запада на восток, поперёк — с юга на север
        public Vector2 Get(Vector2 point, bool isAcross) {
            float x = Mathf.Clamp(point.x / Step, 0f, _angles.GetLength(0) - 1.01f), y = Mathf.Clamp(point.y / Step, 0f, _angles.GetLength(1) - 1.01f);
            int left = (int)x, bottom = (int)y;
            float angle = Mathf.Lerp(Mathf.Lerp(_angles[left, bottom], _angles[left + 1, bottom], x - left), Mathf.Lerp(_angles[left, bottom + 1], _angles[left + 1, bottom + 1], x - left), y - bottom);
            float radians = (angle + (isAcross ? 90f : 0f)) * Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));
        }
    }
}
