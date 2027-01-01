using LevelGeneration;
using UnityEngine;

namespace Survival {
    // Логово: комната, где спит, и беспокойство. Когда оно дойдёт до единицы, хозяин уйдёт искать другое
    public class CreatureHome {
        public Room Room { get; }
        public Vector2Int Bed { get; }
        public PlacedHouse House => Room.House;

        // Вход уже открыт. До этого в дом не попасть
        public bool IsOpened { get; set; }
        public float Unrest { get; private set; }
        public bool IsUnbearable => Unrest >= 1f;

        public CreatureHome(Room room, Vector2Int bed) {
            Room = room;
            Bed = bed;
        }

        public void Disturb(float amount) => Unrest += amount;
        public void Calm(float amount) => Unrest = Mathf.Max(0f, Unrest - amount);
    }
}
