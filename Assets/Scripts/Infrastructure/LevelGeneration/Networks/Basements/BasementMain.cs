using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Магистраль вдоль прохода или труба вдоль ряда стояков: лежит прямо, а ветки подключаются где угодно.
    // Здесь и в раскладке x — вдоль магистралей, y — поперёк дома, z — вверх
    public class BasementMain {
        // Лежак канализации опускается к выпуску ступенькой через каждые столько клеток
        private const float StepLength = 6f, StepDrop = 4f / 32f;

        public readonly BasementPipe Pipe;
        public readonly float Across, Height;

        // Где поперёк дома к ней спускаются ветки: перед соседними трубами той же стены. null — прямо над ней
        public readonly float? Front;

        // Ветки: стояк по соседству подключается к ближней из них, а не тянет свою
        public readonly List<BasementPipe> Branches = new();

        // Куда течёт канализация. У остальных труб уклона нет
        private readonly float? _outlet;
        private readonly List<float> _taps = new();

        public bool IsUsed => _taps.Count > 0;
        public float Min => _taps.Min();
        public float Max => _taps.Max();

        public BasementMain(NetworkKind kind, bool isReturn, PipeThickness thickness, float across, float height, float? front = null, float? outlet = null) {
            Pipe = new BasementPipe { Kind = kind, IsReturn = isReturn, Thickness = thickness };
            Across = across;
            Height = height;
            Front = front;
            _outlet = outlet;
        }

        public void AddTap(float along) => _taps.Add(along);

        public Vector3 GetPoint(float along) => new(along, Across, GetHeight(along));

        // Высота оси напротив along
        private float GetHeight(float along) => _outlet is { } outlet ? Height + Mathf.FloorToInt(Mathf.Abs(along - outlet) / StepLength) * StepDrop : Height;

        // От первой ветки до последней
        public Vector3[] GetWay() {
            List<Vector3> way = new() { GetPoint(Min) };
            if (_outlet is { } outlet) {
                IEnumerable<int> steps = Enumerable.Range(1, Mathf.CeilToInt((Max - Min) / StepLength) + 1);
                foreach (int step in steps.Select(s => -s).Concat(steps).OrderBy(s => s)) {
                    float along = outlet + step * StepLength, high = Height + Mathf.Abs(step) * StepDrop, low = high - StepDrop;
                    if (along >= Min && along <= Max) {
                        way.Add(new Vector3(along, Across, step < 0 ? high : low));
                        way.Add(new Vector3(along, Across, step < 0 ? low : high));
                    }
                }
            }

            way.Add(GetPoint(Max));
            return way.Where((p, i) => i == 0 || p != way[i - 1]).ToArray();
        }
    }
}
