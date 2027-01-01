namespace AI.Node.Jobs {
	public class Job_Craft : Selector {
		public Job_Craft(Settler settler, ICraftingService craftingService) {
			var move = new ConditionalAction()
				.Do(new Action_MoveToPos(settler))
				.While(() => CanCraft(settler));

			var craft = new ConditionalAction()
				.Do(new Action_Craft(settler))
				.While(() => CanCraft(settler) && HasWater(settler));

			AddChild(new Sequence()
				.AddChild(new Action_FindCraftingStationWithCraftJob(settler, craftingService))
				.AddChild(new Action_FetchWater(settler, () => settler.Data.targets.CraftingStation is { NeedsWater: true } station ? station : null))
				.AddChild(move)
				.AddChild(craft));
			AddChild(new Action_ClearCraft(settler));
		}

		private static bool HasWater(Settler settler) {
			CraftingStation station = settler.Data.targets.CraftingStation;
			return !station.NeedsWater || settler.Waterer.HasWater(station);
		}

		private static bool CanCraft(Settler settler) {
			CraftingStation station = settler.Data.targets.CraftingStation;
			return station && station.CanCraft() && (!station.NeedsWater || settler.Waterer.CanGetWater(station));
		}
	}
}
