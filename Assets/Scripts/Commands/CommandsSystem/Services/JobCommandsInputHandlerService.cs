using System;
using UniRx;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.LowLevel;

public class JobCommandsInputHandlerService : IJobCommandsInputHandlerService, IUpdatable {
    private readonly IInputService _input;
    private readonly IPhysicsService _physics;
    private readonly IUpdateService _updateService;
    private readonly INetworkService _networkService;
    private readonly IExplorationService _exploration;

    public Action<JobType> OnJobChanged { get; set; }
    public ReactiveProperty<JobType> PendingCommand { get; set; } = new();
    public bool IsEnabled { get; set; } = true;
    public Func<CommandTarget, JobType, bool> DirectOrder { get; set; }
    public Func<Vector2Int, bool> DirectMove { get; set; }

    private CommandTarget _hintedTarget;

    public JobCommandsInputHandlerService(IInputService input, IPhysicsService physics, IUpdateService updateService, INetworkService networkService,
        IExplorationService exploration) {
        _input = input;
        _physics = physics;
        _updateService = updateService;
        _networkService = networkService;
        _exploration = exploration;
        _updateService.Register(this);
    }

    public void Update() {
        HandleInput();
        UpdateHint();
    }

    // Подсвечиваем предмет под курсором, если выбранный инструмент к нему применим
    private void UpdateHint() {
        UpdateExploreHint();
        CommandTarget target = GetOrderableTarget();
        if (_hintedTarget != null && _hintedTarget != target) {
            _hintedTarget.HideOrderHint();
        }

        _hintedTarget = target;
        if (target != null) {
            target.ShowOrderHint(PendingCommand.Value);
        }
    }

    private void UpdateExploreHint() {
        if (IsEnabled && PendingCommand.Value == JobType.Explore && !EventSystem.current.IsPointerOverGameObject()) {
            _exploration.ShowHint(GetCellUnderCursor());
        } else {
            _exploration.HideHint();
        }
    }

    private Vector2Int GetCellUnderCursor() {
        return Vector2Int.RoundToInt(_input.GetWorldMousePosition());
    }

    private CommandTarget GetOrderableTarget() {
        if (!IsEnabled || PendingCommand.Value == JobType.None || EventSystem.current.IsPointerOverGameObject()) {
            return null;
        }

        CommandTarget target = _physics.Raycast<CommandTarget>(_input.GetWorldMousePosition(), Vector2.zero);
        return target != null && target.CanOrder(PendingCommand.Value) ? target : null;
    }

    private void HandleInput() {
        if (!IsEnabled) {
            return;
        }
        if (_input.GetKeyDown(KeyCode.D)) OnJobChanged?.Invoke(JobType.Destroy);
        if (_input.GetKeyDown(KeyCode.W)) OnJobChanged?.Invoke(JobType.Water);
        if (_input.GetKeyDown(KeyCode.S)) OnJobChanged?.Invoke(JobType.Search);
        if (_input.GetKeyDown(KeyCode.H)) OnJobChanged?.Invoke(JobType.Transport);
        if (_input.GetKeyDown(KeyCode.C)) OnJobChanged?.Invoke(JobType.Cancel);
        if (_input.GetKeyDown(KeyCode.E)) OnJobChanged?.Invoke(JobType.Explore);
        
        
        if (_input.GetKeyDown(KeyCode.Escape)) OnJobChanged?.Invoke(JobType.None);

        if (PendingCommand.Value == JobType.None) {
            return;
        }

        if (_input.GetMouseButtonDown(MouseButton.Left) && !EventSystem.current.IsPointerOverGameObject()) {
            if (TryHandleExploring(GetCellUnderCursor())) {
                return;
            }

            CommandTarget target = _physics.Raycast<CommandTarget>(_input.GetWorldMousePosition(), Vector2.zero);
            if (target != null) {
                if (PendingCommand.Value == JobType.Cancel) {
                    CancelCommand(target);
                    return;
                }

                CreateCommand(target);
            }
        }
    }

    // Повторный клик по отметке или инструмент «отменить» снимают её
    private bool TryHandleExploring(Vector2Int cell) {
        bool isExploring = PendingCommand.Value == JobType.Explore;
        if (_exploration.HasMyOrder(cell) && (isExploring || PendingCommand.Value == JobType.Cancel)) {
            _exploration.Cancel(cell);
            return true;
        }

        if (isExploring && (DirectMove == null || !DirectMove(cell))) {
            _exploration.Order(cell);
        }

        return isExploring;
    }

    private void CancelCommand(CommandTarget target) {
        target.CancelJob();
    }

    private void CreateCommand(CommandTarget target) {
        if (DirectOrder != null && DirectOrder(target, PendingCommand.Value)) {
            return;
        }

        target.TrySetJob(PendingCommand.Value, _networkService.MyRace.Value);
    }

    public void Dispose() {
        PendingCommand?.Dispose();
        _updateService.Unregister(this);
    }
}