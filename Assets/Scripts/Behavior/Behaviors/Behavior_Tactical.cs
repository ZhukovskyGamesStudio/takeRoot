using AI.Node;
using AI.Node.Jobs;

namespace AI.Behaviors {
	// Прямое управление: поселенец делает только то, что приказал игрок
	public class Behavior_Tactical : Selector {
		public Behavior_Tactical(Settler settler, IResourceManager resources, IStorageService storages, IBuildingService building,
			ICraftingService crafting, IResearchService researches) {
			var data = settler.Data.tactical;
			var attack = new Sequence()
				.AddChild(new Conditional(() => data.Target))
				.AddChild(new Action_PickPosNearZombie(settler))
				.AddChild(new ConditionalAction()
					.Do(new Action_TacticalMove(settler))
					.While(() => data.HasTacticalMovePos && data.Target && data.TacticalMovePos == data.Target.Position))
				.AddChild(new Action_TacticalAttack(settler));

			var move = new ConditionalAction()
				.Do(new Action_TacticalMove(settler))
				.While(() => data.HasTacticalMovePos && !data.Target);

			var job = new Sequence()
				.AddChild(new Conditional(() => settler.Data.HasJob))
				.AddChild(new Selector()
					.AddChild(new Job_Search(settler))
					.AddChild(new Job_Destroy(settler))
					.AddChild(new Job_Destroy(settler, JobType.BreakDoor))
					.AddChild(new Job_Water(settler))
					.AddChild(new Job_HaulToStorage(settler, resources, storages, r => Job_HaulToStorage.IsAssignedTo(r, settler)))
					.AddChild(new ResetJobOnSettler(settler)));

			var build = new Sequence()
				.AddChild(new Conditional(() => data.Blueprint))
				.AddChild(new Selector()
					.AddChild(new Job_Build(settler, building))
					.AddChild(new Job_HaulResourceForBuilding(settler, building, resources)));

			var research = new Sequence()
				.AddChild(new Conditional(() => data.Work == TacticalWork.Research))
				.AddChild(new Job_Research(settler, researches));

			var craft = new Sequence()
				.AddChild(new Conditional(() => data.Work == TacticalWork.Craft))
				.AddChild(new Selector()
					.AddChild(new Job_Craft(settler, crafting))
					.AddChild(new Job_HaulResourceForCrafting(settler, crafting, resources)));

			AddChild(new Behavior_Death(settler));
			AddChild(attack);
			AddChild(move);
			AddChild(job);
			AddChild(build);
			AddChild(research);
			AddChild(craft);
		}
	}
}
