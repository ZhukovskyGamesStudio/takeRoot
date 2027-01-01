using System;
using GameResources;

namespace AI {
    [Serializable]
    public class Settler_TransportToStorage {
        public Resource resource;
        public Storage storage;
        public ResourceType reservedType;
        public int amount;
        public bool isInHands;

        // Кучка, за которой свернули по пути: место под неё занято, но в руках её ещё нет
        public int extraAmount;
    }
}
