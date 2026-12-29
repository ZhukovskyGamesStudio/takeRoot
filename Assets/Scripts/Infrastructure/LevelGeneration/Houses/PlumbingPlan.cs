using System.Collections.Generic;
using UnityEngine;

namespace LevelGeneration {
    // Водопровод одного этажа: трубы идут в стенах у самого пола, а под дверями — под полом
    public class PlumbingPlan {
        // По каким клеткам идёт труба и куда из них продолжается
        public readonly Dictionary<Vector2Int, WireSides> Cold = new(), Hot = new();
        public readonly List<PipePoint> Points = new();

        // Под полом первого этажа: от ввода к стоякам, а в частном доме к водомеру. Стены им не нужны
        public readonly Dictionary<Vector2Int, WireSides> ColdUnder = new(), HotUnder = new();

        // Куда вода приходит снизу: стояк, а если всё на первом этаже, то счётчик. По ним её ведёт подвал
        public readonly List<(Vector2Int Position, bool HasHot)> Feeds = new();

        // Те же трубы по квартирам, ключ — PipePoint.Flat: в одной стене трубы соседей лежат рядом. Начинаются у стояка
        public readonly Dictionary<int, PlumbingPlan> Flats = new();
    }

    public class PipePoint {
        public PipePointType Type;

        // Клетка стены
        public Vector2Int Position;

        // На сколько клеток выше труб
        public int Height;
        public bool HasCold = true, HasHot;

        // Номер квартиры, 0 — общее место или отдельный дом
        public int Flat;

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
        Riser,

        // Ввод на весь дом. Meter — краны и счётчики одной квартиры
        Inlet
    }
}
