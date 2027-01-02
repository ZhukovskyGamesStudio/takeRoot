using System.Collections.Generic;
using UnityEngine;

namespace LevelGeneration {
    // Все сети клетки города: что лежит под землёй и висит на столбах. Координаты в клетках игры, как у всего плана
    public class DistrictNetworks {
        public readonly List<NetworkNode> Nodes = new();
        public readonly List<NetworkLine> Lines = new();
    }

    // Линия между двумя узлами. От From к To идёт ток, вода, тепло и газ, а стоки — от To к From
    public class NetworkLine {
        public NetworkKind Kind;
        public NetworkNode From, To;

        // Вместе с концами
        public List<Vector2> Points;
        public bool IsOverhead;

        // Магистраль: толще обычной
        public bool IsTrunk;

        // Лежит вдоль улицы: к ней подключаются
        public bool IsStreet;
    }

    public class NetworkNode {
        public NetworkNodeType Type;

        // Чей это люк или узел
        public NetworkKind Kind;
        public Vector2 Position;

        // Чей это ввод или в каком здании стоит узел
        public PlacedHouse House;

        // Столб, фонарь, шкаф, ларёк
        public FurniturePlan Object;

        // Приходит из города: здесь начинается всё живое. У стоков сюда всё утекает
        public bool IsSource;

        // Врезка в уличную трубу: сама труба на соседнем куске города, при сборке карты они соединятся
        public bool IsTap;

        // Здесь сеть можно перекрыть или отключить
        public bool HasSwitch;
    }

    public enum NetworkNodeType {
        // Край карты: дальше сеть идёт по городу
        Edge,

        // Изгиб или ответвление, снаружи ничего не видно
        Joint,

        // Колодец под круглым люком
        Manhole,

        // Тепловая камера: два люка рядом
        HeatChamber,

        // Решётка ливнёвки у бордюра
        DrainGrate,

        // Пожарный гидрант в колодце водопровода
        Hydrant,
        Transformer,
        HeatPoint,
        GasPoint,
        TelecomCabinet,
        Pole,
        Lamp,

        // Ввод в дом, ларёк или остановку
        Inlet
    }
}
