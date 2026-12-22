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
    }
}
