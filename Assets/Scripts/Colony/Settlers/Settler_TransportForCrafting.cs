using System;
using GameResources;

namespace AI {
    [Serializable]
    public class Settler_TransportForCrafting {
        public IResourceSource resourceToHaul;
        public ResourceType reservedType;
        public int amountToPick;
        public CraftingStation craftingStation;

        public ResourceData resourceInHands;
        public bool HasSource => resourceToHaul is { IsAvailable: true };
        public bool HasResourceInHands => resourceInHands.ResourceType != ResourceType.None;
    }
}