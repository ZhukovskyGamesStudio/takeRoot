using System.Collections.Generic;
using UnityEngine;

namespace LevelGeneration {
    // Отопление, стоки, газ или связь одного этажа. Проводка и водопровод описаны отдельно, в WiringPlan и PlumbingPlan
    public class HouseNetwork {
        public NetworkKind Kind;

        // Внутри стен
        public readonly Dictionary<Vector2Int, WireSides> Lines = new();

        // Под полом: разводка подвала или подполья. Стены ей не нужны
        public readonly Dictionary<Vector2Int, WireSides> Under = new();
        public readonly List<HouseNode> Nodes = new();
    }

    public class HouseNode {
        public HouseNodeType Type;

        // Клетка стены, а у того, что стоит на полу, клетка пола
        public Vector2Int Position;

        // На сколько клеток выше пола
        public float Height;

        // Номер квартиры, 0 — общее
        public int Flat;

        // Что подключено
        public FurniturePlan Device;

        // В соседней клетке труба выходит из счётчика и спускается обратно
        public Vector2Int? Exit;
        public WallItemPlan Item;
    }

    public enum HouseNodeType {
        // Сюда приходит труба с улицы, у стоков отсюда уходит
        Inlet,

        // Стояк на соседний этаж
        Riser,

        // Узел ввода тепла с задвижками и приборами
        HeatNode,
        Boiler,
        Radiator,
        TowelRail,

        // Слив прибора
        Drain,
        GasMeter,
        Stove,

        // Розетка телевизора и интернета
        Outlet,

        // Коробка связи в подъезде или коридоре
        TelecomBox
    }

    // Где сеть проходит сквозь наружную стену первого этажа. Уличная линия приходит ровно сюда
    public class HouseInlet {
        public NetworkKind Kind;

        // Клетка наружной стены
        public Vector2Int Position;

        // С какой стороны дома подходить
        public Side Side;
    }
}
