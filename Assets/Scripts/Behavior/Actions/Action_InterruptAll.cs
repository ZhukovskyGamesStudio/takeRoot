using CodeBase.Services;
using Survival;

namespace AI.Node.Jobs {
	// Бросает всё, чем занят поселенец, и освобождает занятые им станции, ресурсы и чертежи
	public class Action_InterruptAll : BTNode {
		private readonly Settler _settler;
		private readonly BTNode[] _clears;
		private readonly IWorkPriorityService _works;

		public Action_InterruptAll(Settler settler, IResourceManager resources) {
			_settler = settler;
			_works = ServiceLocator.Container.Single<IWorkPriorityService>();
			_clears = new BTNode[] {
				new ResetJobOnSettler(settler),
				new Action_ClearHaulBuilding(settler, resources),
				new Action_ClearBuilding(settler),
				new Action_ClearHaulCrafting(settler, resources),
				new Action_ClearHaulToStorage(settler, resources),
				new Action_ClearResearch(settler),
				new Action_ClearTimeMachine(settler)
			};
		}

		public override BTNodeState Evaluate() {
			foreach (BTNode clear in _clears) {
				clear.Evaluate();
			}

			LeaveStations();
			LeaveNeeds();
			foreach (ExtraWork extra in _works.ExtraWorks) {
				extra.Cancel?.Invoke(_settler);
			}

			_settler.Builder.Cancel();
			_settler.Crafter.Cancel();
			_settler.CareGiver.Cancel();
			_settler.DinamoCharger.Cancel();
			_settler.Farmer.Cancel();
			_settler.Waterer.Cancel();

			_settler.Data.HasMovePos = false;
			_settler.Data.IsIdle = false;
			return _state = BTNodeState.Success;
		}

		private void LeaveStations() {
			Settler_Targets targets = _settler.Data.targets;
			if (targets.CraftingStation) {
				targets.CraftingStation.Crafters[_settler.Race] = null;
			}

			if (targets.DinamoMachine) {
				targets.DinamoMachine.DinamoCharger = null;
			}

			if (targets.CoolerToFill) {
				targets.CoolerToFill.Filler = null;
			}

			if (targets.FarmingPlot) {
				targets.FarmingPlot.Farmer = null;
			}

			if (targets.CareStation) {
				targets.CareStation.ReleaseCaregiverSettler();
			}

			targets.CraftingStation = null;
			targets.DinamoMachine = null;
			targets.CoolerToFill = null;
			targets.FarmingPlot = null;
			targets.CareStation = null;
		}

		private void LeaveNeeds() {
			Settler_Targets targets = _settler.Data.targets;
			Settler_Needs needs = _settler.Data.needs.Value;

			if (needs.Energy.isSleeping) {
				needs.Energy.energyChange = needs.Energy.defaultEnergyChange;
				_settler.WakeUp();
				if (targets.Bed) {
					_settler.TeleportToPos(targets.Bed.NearPos.position);
				}
			}

			if (targets.Bed) {
				targets.Bed.ReleaseBed();
			}

			if (targets.SitOnCareStation) {
				if (targets.SitOnCareStation.CareSettlerReady) {
					_settler.TeleportToPos(targets.SitOnCareStation.NearPos.position);
					_settler.StopReceivingCare();
				}

				targets.SitOnCareStation.ReleaseCareSettler();
			}

			if (targets.ElectricitySource.Exists()) {
				if (needs.SatietyData.isDrinking) {
					targets.ElectricitySource.Disconnect();
				}

				targets.ElectricitySource.User = null;
			}

			if (needs.SatietyData.isDrinking) {
				_settler.WorkerAnimator.ResetToIdle();
				needs.SatietyData.isDrinking = false;
			}

			targets.ElectricitySource = null;
			targets.Cooler = null;
			targets.Tap = null;
			targets.OpenWater = null;
		}
	}
}
