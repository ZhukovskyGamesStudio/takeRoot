namespace AI.Node.Jobs {
	public class Job_Craft : Selector {
		public Job_Craft(Settler settler, ICraftingService craftingService) {
			var move = new ConditionalAction()
				.Do(new Action_MoveToPos(settler))
				.While(() => CanCraft(settler));

			var craft = new ConditionalAction()
				.Do(new Action_Craft(settler))
				.While(() => CanCraft(settler));

			AddChild(new Sequence()
				.AddChild(new Action_FindCraftingStationWithCraftJob(settler, craftingService))
				.AddChild(move)
				.AddChild(craft));
			AddChild(new Action_ClearCraft(settler));
		}

		private static bool CanCraft(Settler settler) {
			CraftingStation station = settler.Data.targets.CraftingStation;
			return station && station.CanCraft();
		}
	}
}
