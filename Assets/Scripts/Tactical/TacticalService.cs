using System;
using System.Collections.Generic;
using System.Linq;
using CodeBase.Services;
using UnityEngine;
using UnityEngine.InputSystem.LowLevel;

public class TacticalService : ITacticalService, IUpdatable {
	private readonly IGridService _gridService;
	private readonly ISelectionService _selection;
	private readonly IUpdateService _update;
	private readonly IInputService _input;
	private readonly IPhysicsService _physics;
	private readonly INetworkService _network;
	private IBuildingService _building;

	private const int SEARCH_RADIUS = 3;
	private const int MAX_CELLS_TO_CHECK = 16;

	public Action OnTacticalChanged { get; set; }
	public Action<Vector2, bool> OnOrderGiven { get; set; }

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

	private bool IsPlacingBlueprint => (_building ??= ServiceLocator.Container.Single<IBuildingService>()).IsPlacing;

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
		Vector3Int? destination = FindClosestReachable(settler, cell);
		if (destination.HasValue) {
			settler.SetTacticalValuesServerRpc(destination.Value, true);
		}

		OnOrderGiven?.Invoke((Vector3)(destination ?? cell), destination.HasValue);
	}

	// Клик по мебели или стене — это просьба подойти поближе, а не ошибка
	private Vector3Int? FindClosestReachable(AI.Settler settler, Vector3Int cell) {
		List<Vector3Int> cells = new();
		for (int x = -SEARCH_RADIUS; x <= SEARCH_RADIUS; x++)
		for (int y = -SEARCH_RADIUS; y <= SEARCH_RADIUS; y++) {
			cells.Add(cell + new Vector3Int(x, y));
		}

		Vector3 position = settler.transform.position;
		return cells
			.Where(c => !_gridService.IsOccupiedPos(c))
			.OrderBy(c => (c - cell).sqrMagnitude)
			.ThenBy(c => (c - position).sqrMagnitude)
			.Take(MAX_CELLS_TO_CHECK)
			.Where(c => settler.Mover.HasPath(new Vector2(c.x, c.y)))
			.Select(c => (Vector3Int?)c)
			.FirstOrDefault();
	}

	public void Update() {
		if (_input.GetKeyDown(KeyCode.Space) && TryGetSelectedSettler(out _)) {
			OnTacticalChanged?.Invoke();
		}

		if (!_input.GetMouseButtonDown(MouseButton.Right) || IsPlacingBlueprint) {
			return;
		}

		if (TryGetSelectedSettler(out AI.Settler settler)) {
			// Приказ выбранному поселенцу сам берёт его под управление
			if (!settler.Data.tactical.IsTactical) {
				OnTacticalChanged?.Invoke();
			}

			OrderAtCursor(settler);
		} else {
			// Приказывать некому: пусть будет видно, что клик засчитан
			OnOrderGiven?.Invoke(_input.GetWorldMousePosition(), false);
		}
	}

	private void OrderAtCursor(AI.Settler settler) {
		Vector2 cursor = _input.GetWorldMousePosition();
		AI.Zombie zombie = _physics.Raycast<AI.Zombie>(cursor, Vector2.zero);
		if (zombie != null) {
			settler.SetTacticalTargetServerRpc(zombie.Position);
			OnOrderGiven?.Invoke(cursor, true);
			return;
		}

		CommandTarget target = _physics.Raycast<CommandTarget>(cursor, Vector2.zero, t => t.IsExplored);
		if (target != null && TryPickOrder(target, out JobType job)) {
			settler.GiveOrderServerRpc(target.NetworkObject, job);
			OnOrderGiven?.Invoke(target.GetVisibleBounds().center, true);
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

		if (target.CanPerform(JobType.BreakDoor)) {
			job = JobType.BreakDoor;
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
