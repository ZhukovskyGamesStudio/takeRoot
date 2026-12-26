using UniRx;
using UnityEngine;
using UnityEngine.InputSystem.LowLevel;

public class SelectionService : ISelectionService, IUpdatable {
    private readonly IInputService _input;
    private readonly IPhysicsService _physics;
    private readonly IUpdateService _updateService;
    private readonly ICommandService _commandService;
    public ReactiveProperty<Selectable> SelectedReactive { get; set; } = new(null);
    public ReactiveProperty<bool> IsEnabled { get; set; } = new(true);

    public SelectionService(IInputService inputService, IPhysicsService physics, IUpdateService updateService, ICommandService commandService) {
        _input = inputService;
        _physics = physics;
        _updateService = updateService;
        _commandService = commandService;
        updateService.Register(this);
    }

    public void Update() {
        if (!IsEnabled.Value) {
            return;
        }

        if (_input.GetMouseButtonDown(MouseButton.Left)) {
            Selectable selectable = _physics.Raycast<Selectable>(_input.GetWorldMousePosition(), Vector2.zero, IsVisible);
            // Второй клик по выбранному поселенцу не должен снимать с него выделение
            if (selectable != null && selectable == SelectedReactive.Value && selectable is SettlerSelectable) {
                return;
            }

            if (selectable != null && selectable != SelectedReactive.Value) {
                Unselect();
                Select(selectable);
            } else {
                Unselect();
            }
        }
    }

    private static bool IsVisible(Selectable selectable) {
        return !selectable.TryGetComponent(out CommandTarget target) || target.IsExplored;
    }

    public void Unselect() {
        if (SelectedReactive.Value == null) {
            return;
        }

        SelectedReactive.Value.SetSelected(false);
        SelectedReactive.Value = null;
    }

    public void SelectSettler(SettlerSelectable settler) {
        Unselect();
        Select(settler);
    }

    private void Select(Selectable selectable) {
        SelectedReactive.Value = selectable;
        selectable.SetSelected(true);
    }

    public void Dispose() {
        _updateService.Unregister(this);
    }
}