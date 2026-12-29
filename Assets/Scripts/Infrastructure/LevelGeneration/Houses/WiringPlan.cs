using System;
using System.Collections.Generic;
using UnityEngine;

namespace LevelGeneration {
    // Проводка одного этажа: где провод идёт внутри стен и что к нему подключено
    public class WiringPlan {
        // Провода ведут под потолком, над дверями, и к розеткам, щитку и выключателям спускают вниз
        public const int RunHeight = 5;

        // По каким клеткам идёт провод и в какие соседние клетки он из них продолжается
        public readonly Dictionary<Vector2Int, WireSides> Wires = new();
        public readonly List<WirePoint> Points = new();

        // Клетки, где провод идёт не в стене, а по потолку к лампе
        public readonly HashSet<Vector2Int> Overhead = new();

        // Ток каких автоматов идёт по проводу в этой клетке
        public readonly Dictionary<Vector2Int, Circuits> Loads = new();

        // Из какой розетки работает прибор
        public readonly Dictionary<FurniturePlan, WirePoint> Devices = new();

        public void Connect(Vector2Int from, Vector2Int to) {
            WireSides side = GetSide(to - from);
            Wires[from] = Wires.GetValueOrDefault(from) | side;
            Wires[to] = Wires.GetValueOrDefault(to) | GetSide(from - to);
        }

        public static WireSides GetSide(Vector2Int step) {
            return step.x > 0 ? WireSides.Right : step.x < 0 ? WireSides.Left : step.y > 0 ? WireSides.Up : WireSides.Down;
        }
    }

    // Концы провода: ввод, щиток, розетки, лампы
    public class WirePoint {
        public WirePointType Type;

        // Клетка стены, а у лампы — клетка пола под ней
        public Vector2Int Position;

        // На сколько клеток выше пола. Провод спускается сюда из-под потолка
        public float Height;

        // Чей это прибор, если точка сделана под него
        public FurniturePlan Device;

        // Из какой комнаты в розетку включают
        public RoomPlan Room;

        // Розетку видно в комнате: она на той стене, что смотрит на нас
        public bool IsSeen;

        // Какой автомат её отключает
        public Circuits Circuit;
    }

    public enum WirePointType {
        // Счётчик снаружи, сюда приходит провод с улицы
        Meter,
        Panel,
        Socket,

        // Для плиты
        BigSocket,
        Lamp,

        // Кондиционер, вытяжка: подключены без розетки
        Fixed,

        // Стояк на соседний этаж
        Riser,

        // Фонарь у крыльца
        WallLamp
    }

    // Автоматы в щитке частного дома. В проводе может идти ток сразу нескольких
    [Flags]
    public enum Circuits {
        None = 0,

        // Вводной: через него идёт весь ток дома
        Main = 1,
        Lamps = 2,
        Sockets = 4,

        // Розетки кухни и ванной
        Kitchen = 8,
        Stove = 16,

        // Второй этаж целиком
        Upper = 32,

        // Не автомат: провод от столба до щитка, под током всегда
        Street = 64
    }

    [Flags]
    public enum WireSides {
        None = 0,
        Up = 1,
        Right = 2,
        Down = 4,
        Left = 8
    }
}
