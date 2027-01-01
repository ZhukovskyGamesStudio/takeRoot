using System;
using GameResources;

namespace AI {
	[Serializable]
	public class Settler_TransportForBuilding {
		public BuildingBlueprint buildingBlueprint;
		public IResourceSource resourceToHaul;
		public ResourceType reservedType;
		public int amountToPick;

		// Уже занятая, но ещё не поднятая добавка из соседней кучки. Входит в amountToPick
		public int extraToPick;
		public ResourceData resourceInHands;

		public bool HasResourceInHands => resourceInHands != null && resourceInHands.ResourceType != ResourceType.None;
		public bool HasSource => resourceToHaul is { IsAvailable: true };
	}
}