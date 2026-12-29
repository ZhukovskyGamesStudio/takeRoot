using UnityEngine;

namespace LevelGeneration {
    // Батарея: под окном или у голой стены. Position — середина её куска стены
    public class RadiatorPlace {
        public int Storey;
        public RoomPlan Room;
        public Vector2Int Position;

        // С какой стороны комнаты стена
        public Side Side;

        // Повешенная батарея, если её видно
        public WallItemPlan Item;

        public bool IsSideWall => Side is Side.West or Side.East;

        // Вдоль стены и сама стена
        public int Along => IsSideWall ? Position.y : Position.x;
        public int Line => IsSideWall ? Position.x : Position.y;

        // Стена комнаты вместе с углами
        public int From => (IsSideWall ? Room.Bounds.yMin : Room.Bounds.xMin) - 1;
        public int To => IsSideWall ? Room.Bounds.yMax : Room.Bounds.xMax;
    }
}
