namespace AI.Node.Jobs {
	public class Action_Craft : BTNode {
		private readonly Settler _settler;

		public Action_Craft(Settler settler) {
			_settler = settler;
		}

		public override BTNodeState Evaluate() {
			_settler.Crafter.Craft(_settler.Data.targets.CraftingStation);
			return _state = BTNodeState.Running;
		}
	}
}
