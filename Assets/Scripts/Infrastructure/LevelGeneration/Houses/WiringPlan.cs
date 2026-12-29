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

        // Щит на площадке, от которого питается эта квартира
        public Vector2Int? Feeder;

        // Ток каких автоматов идёт по проводу в этой клетке
        public readonly Dictionary<Vector2Int, Circuits> Loads = new();

        // Из какой розетки работает прибор
        public readonly Dictionary<FurniturePlan, WirePoint> Devices = new();

        // Кабели под полом первого этажа: от ввода к щиту и от него к стоякам. Стены им не нужны
        public readonly Dictionary<Vector2Int, WireSides> Under = new();

        // Та же проводка по хозяевам, ключ — WirePoint.Flat, 0 — общее: в одной стене провода соседей лежат рядом, и вместе их не различить.
        // Провод квартиры начинается у щита площадки. В частном доме, школе и отдельном магазине хозяин один, и здесь пусто
        public readonly Dictionary<int, WiringPlan> Flats = new();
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

        // Номер квартиры, 0 — общее место или отдельный дом. У магазинов в жилом доме свои номера ниже нуля, см. ShopNumbers
        public int Flat;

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
        WallLamp,

        // Вводный щит всего дома
        MainBoard,

        // Щит на лестничной площадке, от него питаются квартиры этажа
        FloorBoard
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
}
