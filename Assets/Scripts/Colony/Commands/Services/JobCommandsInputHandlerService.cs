using System;
using System.Collections.Generic;
using System.Linq;
using CodeBase.Services;
using Survival;
using UniRx;
using UnityEngine;
using UnityEngine.InputSystem.LowLevel;

public class JobCommandsInputHandlerService : IJobCommandsInputHandlerService, IUpdatable {
    private readonly IInputService _input;
    private readonly IPhysicsService _physics;
    private readonly IUpdateService _updateService;
    private readonly INetworkService _networkService;
    private readonly IExplorationService _exploration;

    public Action<JobType> OnJobChanged { get; set; }
    public ReactiveProperty<JobType> PendingCommand { get; set; } = new();
    public Action<IReadOnlyList<CommandTarget>> OnOrdered { get; set; }
    public bool IsEnabled { get; set; } = true;
    public Func<CommandTarget, JobType, bool> DirectOrder { get; set; }
    public Func<Vector2Int, bool> DirectMove { get; set; }

    // Обводка меньше этого размера считается обычным кликом
    private const float ClickSize = 0.4f;

    private readonly HashSet<CommandTarget> _hinted = new();

    public JobCommandsInputHandlerService(IInputService input, IPhysicsService physics, IUpdateService updateService, INetworkService networkService,
        IExplorationService exploration) {
        _input = input;
        _physics = physics;
        _updateService = updateService;
        _networkService = networkService;
        _exploration = exploration;
        _updateService.Register(this);
        _input.OnSelectionEnd += OnSelectionEnd;
    }

    public void Update() {
        HandleInput();
        UpdateHint();
    }

    // Подсвечиваем предмет под курсором или всё, что обводит игрок, если выбранный инструмент к этому применим
    private void UpdateHint() {
        UpdateExploreHint();
        UpdateCleaningHint();
        List<CommandTarget> targets = GetTargetsToHint();
        foreach (CommandTarget old in _hinted.Where(t => t != null && !targets.Contains(t))) {
            old.HideOrderHint();
        }

        _hinted.Clear();
        _hinted.UnionWith(targets);
        foreach (CommandTarget target in targets) {
            target.ShowOrderHint(PendingCommand.Value);
        }
    }

    private void UpdateExploreHint() {
        if (IsEnabled && PendingCommand.Value == JobType.Explore && !_input.IsPointerOverUi()) {
            _exploration.ShowHint(GetCellUnderCursor());
        } else {
            _exploration.HideHint();
        }
    }

    // «Убрать» указывает на клетки с грязью, а не на предметы
    private void UpdateCleaningHint() {
        bool isCleaning = IsEnabled && PendingCommand.Value == JobType.Clean;
        RectInt? area = null;
        if (isCleaning && _input.CurrentSelection is { } selection && !IsClick(selection)) {
            area = GetCells(selection);
        } else if (isCleaning && !_input.IsPointerOverUi()) {
            area = new RectInt(GetCellUnderCursor(), Vector2Int.one);
        }

        Filth?.ShowHint(area);
    }

    // Регистрируется позже этого сервиса
    private static IFilthService Filth => ServiceLocator.Container.Single<IFilthService>();

    private static RectInt GetCells(Rect area) {
        Vector2Int min = Vector2Int.RoundToInt(area.min);
        return new RectInt(min, Vector2Int.RoundToInt(area.max) - min + Vector2Int.one);
    }

    private Vector2Int GetCellUnderCursor() {
        return Vector2Int.RoundToInt(_input.GetWorldMousePosition());
    }

    private List<CommandTarget> GetTargetsToHint() {
        if (!IsEnabled || PendingCommand.Value is JobType.None or JobType.Explore or JobType.Clean) {
            return new List<CommandTarget>();
        }

        Rect? area = _input.CurrentSelection;
        if (area.HasValue && !IsClick(area.Value)) {
            return GetTargetsInArea(area.Value);
        }

        CommandTarget target = _input.IsPointerOverUi() ? null : GetTargetUnderCursor();
        return target != null && IsHintable(target) ? new List<CommandTarget> { target } : new List<CommandTarget>();
    }

    private CommandTarget GetTargetUnderCursor() {
        return _physics.Raycast<CommandTarget>(_input.GetWorldMousePosition(), Vector2.zero, t => t.IsExplored);
    }

    // Обводка не должна выдавать то, что скрыто под туманом
    private List<CommandTarget> GetTargetsInArea(Rect area) {
        return _physics.OverlapArea<CommandTarget>(area)
            .Where(t => IsHintable(t) && t.IsExplored)
            .ToList();
    }

    private bool IsHintable(CommandTarget target) {
        return target.CanOrder(PendingCommand.Value);
    }

    private static bool IsClick(Rect area) {
        return area.width < ClickSize && area.height < ClickSize;
    }

    private void HandleInput() {
        if (!IsEnabled) {
            return;
        }
        if (_input.GetKeyDown(KeyCode.D)) OnJobChanged?.Invoke(JobType.Destroy);
        if (_input.GetKeyDown(KeyCode.W)) OnJobChanged?.Invoke(JobType.Water);
        if (_input.GetKeyDown(KeyCode.S)) OnJobChanged?.Invoke(JobType.Search);
        if (_input.GetKeyDown(KeyCode.H)) OnJobChanged?.Invoke(JobType.Transport);
        if (_input.GetKeyDown(KeyCode.G)) OnJobChanged?.Invoke(JobType.Clean);
        if (_input.GetKeyDown(KeyCode.C)) OnJobChanged?.Invoke(JobType.Cancel);
        if (_input.GetKeyDown(KeyCode.E)) OnJobChanged?.Invoke(JobType.Explore);
        
        
        if (_input.GetKeyDown(KeyCode.Escape)) OnJobChanged?.Invoke(JobType.None);

        if (PendingCommand.Value == JobType.None) {
            return;
        }

        if (_input.GetMouseButtonDown(MouseButton.Left) && !_input.IsPointerOverUi()) {
            TryHandleExploring(GetCellUnderCursor());
        }
    }

    // Приказ отдаётся, когда кнопку отпустили: до этого неясно, клик это или обводка
    private void OnSelectionEnd(Rect area) {
        if (!IsEnabled || PendingCommand.Value == JobType.None || PendingCommand.Value == JobType.Explore) {
            return;
        }

        if (PendingCommand.Value is JobType.Clean or JobType.Cancel) {
            Filth.Order(GetCells(area), PendingCommand.Value == JobType.Clean);
        }

        if (PendingCommand.Value == JobType.Clean) {
            return;
        }

        if (IsClick(area)) {
            CommandTarget target = GetTargetUnderCursor();
            if (target != null) {
                HandleClick(target);
            }

            return;
        }

        List<CommandTarget> targets = GetTargetsInArea(area);
        foreach (CommandTarget target in targets) {
            if (PendingCommand.Value == JobType.Cancel) {
                CancelCommand(target);
            } else {
                target.TrySetJob(PendingCommand.Value, _networkService.MyRace.Value);
            }
        }

        OnOrdered?.Invoke(targets);
    }

    private void HandleClick(CommandTarget target) {
        if (PendingCommand.Value == JobType.Cancel) {
            CancelCommand(target);
        } else {
            CreateCommand(target);
        }
    }

    // Повторный клик по отметке или инструмент «отменить» снимают её
    private void TryHandleExploring(Vector2Int cell) {
        bool isExploring = PendingCommand.Value == JobType.Explore;
        if (_exploration.HasMyOrder(cell) && (isExploring || PendingCommand.Value == JobType.Cancel)) {
            _exploration.Cancel(cell);
            return;
        }

        if (isExploring && (DirectMove == null || !DirectMove(cell))) {
            _exploration.Order(cell);
        }
    }

    private void CancelCommand(CommandTarget target) {
        if (!target.CanOrder(JobType.Cancel)) {
            return;
        }

        if (target.TryGetComponent(out BuildingBlueprint blueprint)) {
            blueprint.CancelPlacement();
        } else {
            target.CancelJob();
        }
    }

    private void CreateCommand(CommandTarget target) {
        JobType job = PendingCommand.Value;
        if (DirectOrder != null && DirectOrder(target, job)) {
            return;
        }

        target.TrySetJob(job, _networkService.MyRace.Value);
        OnOrdered?.Invoke(new List<CommandTarget> { target });
    }

    public void Dispose() {
        PendingCommand?.Dispose();
        _input.OnSelectionEnd -= OnSelectionEnd;
        _updateService.Unregister(this);
    }
}