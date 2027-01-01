using System;
using UnityEngine;

namespace AI {
    [Serializable]
    public class Settler_TransportToStorage {
        public IResourceSource resource;
        public Storage storage;
        public ResourceType reservedType;
        public int amount;
        public bool isInHands;

        // Кучка, за которой свернули по пути: место под неё занято, но в руках её ещё нет
        public int extraAmount;

        // Занимает и вещь, и место под неё: за остальным придёт кто-то ещё
        public void Reserve(IResourceSource source, Storage target) {
            resource = source;
            storage = target;
            reservedType = source.Type;
            amount = Mathf.Min(source.Amount - source.Reserved, target.GetFreeSpace(source.Type));
            isInHands = false;
            source.Reserved += amount;
            target.ReserveSpace(reservedType, amount);
        }
    }
}
