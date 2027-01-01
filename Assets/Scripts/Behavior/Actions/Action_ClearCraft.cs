namespace AI.Node.Jobs {
	public class Action_ClearCraft : BTNode {
		private readonly Settler _settler;

		public Action_ClearCraft(Settler settler) {
			_settler = settler;
		}

		public override BTNodeState Evaluate() {
			CraftingStation station = _settler.Data.targets.CraftingStation;
			if (station) {
				station.Crafters[_settler.Race] = null;
			}

			_settler.Crafter.Cancel();
			_settler.Data.targets.CraftingStation = null;
			return _state = BTNodeState.Failure;
		}
	}
}
