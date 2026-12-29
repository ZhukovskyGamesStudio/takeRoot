using System.Collections.Generic;
using UnityEngine;

namespace LevelGeneration {
    // Водопровод одного этажа: трубы идут в стенах у самого пола, а под дверями — под полом
    public class PlumbingPlan {
        // По каким клеткам идёт труба и куда из них продолжается
        public readonly Dictionary<Vector2Int, WireSides> Cold = new(), Hot = new();
        public readonly List<PipePoint> Points = new();
    }

    public class PipePoint {
        public PipePointType Type;

        // Клетка стены
        public Vector2Int Position;

        // На сколько клеток выше труб
        public int Height;
        public bool HasCold = true, HasHot;

        // У крана: к чему он подведён и где на рисунке смеситель, в клетках от начала дома
        public FurniturePlan Device;
        public Vector2 Mixer;
    }

    public enum PipePointType {
        // Труба с улицы: вводной кран и водомер
        Meter,

        // Греет воду: сюда приходит холодная, отсюда уходит горячая
        Boiler,
        Tap,

        // Стояк на соседний этаж
        Riser
    }
}
