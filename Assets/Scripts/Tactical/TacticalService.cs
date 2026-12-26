using System;
using UnityEngine;
using UnityEngine.InputSystem.LowLevel;

public class TacticalService : ITacticalService, IUpdatable {
	private readonly IGridService _gridService;
	private readonly ISelectionService _selection;
	private readonly IUpdateService _update;
	private readonly IInputService _input;
	private readonly IPhysicsService _physics;
	private readonly INetworkService _network;

	public Action OnTacticalChanged { get; set; }

	public TacticalService(IGridService gridService, ISelectionService selection, IUpdateService update, IInputService input,
		IPhysicsService physics, INetworkService network, IJobCommandsInputHandlerService jobs) {
		_gridService = gridService;
		_selection = selection;
		_update = update;
		_input = input;
		_physics = physics;
		_network = network;
		jobs.DirectOrder = TryGiveOrder;
		jobs.DirectMove = TryMoveTo;
		_update.Register(this);
	}

	public void SetTacticalForSelectedSettlers(bool isOn) {
		if (TryGetSelectedSettler(out AI.Settler settler)) {
			settler.SetTacticalServerRpc(isOn);
		}
	}

	private bool TryGetSelectedSettler(out AI.Settler settler) {
		settler = _selection.SelectedReactive.Value is SettlerSelectable selectable ? selectable.Settler : null;
		return settler != null && settler.Race == _network.MyRace.Value;
	}

	private bool TryGetControlledSettler(out AI.Settler settler) {
		return TryGetSelectedSettler(out settler) && settler.Data.tactical.IsTactical;
	}

	private bool TryGiveOrder(CommandTarget target, JobType job) {
		if (!TryGetControlledSettler(out AI.Settler settler)) {
			return false;
		}

		settler.GiveOrderServerRpc(target.NetworkObject, job);
		return true;
	}

	private bool TryMoveTo(Vector2Int position) {
		if (!TryGetControlledSettler(out AI.Settler settler)) {
			return false;
		}

		MoveTo(settler, new Vector3Int(position.x, position.y));
		return true;
	}

	private void MoveTo(AI.Settler settler, Vector3Int cell) {
		if (!_gridService.IsOccupiedPos(cell)) {
			settler.SetTacticalValuesServerRpc(cell, true);
		}
	}

	public void Update() {
		if (_input.GetKeyDown(KeyCode.Space) && TryGetSelectedSettler(out _)) {
			OnTacticalChanged?.Invoke();
		}

		if (_input.GetMouseButtonDown(MouseButton.Right) && TryGetControlledSettler(out AI.Settler settler)) {
			OrderAtCursor(settler);
		}
	}

	private void OrderAtCursor(AI.Settler settler) {
		Vector2 cursor = _input.GetWorldMousePosition();
		AI.Zombie zombie = _physics.Raycast<AI.Zombie>(cursor, Vector2.zero);
		if (zombie != null) {
			settler.SetTacticalTargetServerRpc(zombie.Position);
			return;
		}

		CommandTarget target = _physics.Raycast<CommandTarget>(cursor, Vector2.zero);
		if (target != null && TryPickOrder(target, out JobType job)) {
			settler.GiveOrderServerRpc(target.NetworkObject, job);
			return;
		}

		Vector3Int cell = new(Mathf.RoundToInt(cursor.x), Mathf.RoundToInt(cursor.y), 0);
		MoveTo(settler, cell);
	}

	// Ломать по правой кнопке нельзя: слишком легко снести свою постройку. Для этого есть инструмент «сломать»
	private static bool TryPickOrder(CommandTarget target, out JobType job) {
		job = JobType.None;
		if (target.TryGetComponent(out BuildingBlueprint _)) {
			return true;
		}

		if (target.CanPerform(JobType.Search) && !target.Searched) {
			job = JobType.Search;
			return true;
		}

		if (target.CanPerform(JobType.Transport)) {
			job = JobType.Transport;
			return true;
		}

		if (target.CanPerform(JobType.Water) && !target.EnoughWater) {
			job = JobType.Water;
			return true;
		}

		return target.TryGetComponent(out ResearchStation _) || target.TryGetComponent(out CraftingStation _);
	}

	public void Dispose() {
		_update.Unregister(this);
	}
}
