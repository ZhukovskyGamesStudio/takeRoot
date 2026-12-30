using System.Collections.Generic;
using UnityEngine;

namespace Survival {
    // Воздух одной комнаты и всё, что на него действует
    public class RoomClimate {
        public readonly Room Room;
        public readonly List<ClimateLink> Links = new();
        public readonly List<Radiator> Radiators = new();
        public readonly List<IClimateSource> Sources = new();

        public float Temperature;

        // Граммов воды в кубометре
        public float Vapor;

        // Дома эта влажность держится сама
        public float OwnHumidity;
        public int WindowCells;
        public int Robots, Plants;

        // Игровой час последнего расчёта
        public float Time;

        public float Size => Mathf.Max(Room.Cells.Count, 6);
        public float Humidity => AirVapor.GetHumidity(Vapor, Temperature);

        public RoomClimate(Room room) {
            Room = room;
        }
    }
}
