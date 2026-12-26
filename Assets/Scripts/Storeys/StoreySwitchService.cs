using System;
using UniRx;
using UnityEngine;
using Object = UnityEngine.Object;

// Какой этаж показывает камера. На игру не влияет: каждый игрок смотрит свой
public class StoreySwitchService : IStoreySwitchService, IUpdatable, IDisposable {
    private readonly ICameraMovementService _camera;
    private readonly IInputService _input;
    private readonly IUpdateService _updateService;

    public bool CanSwitch { get; }
    public IReadOnlyReactiveProperty<bool> IsUpperShown => _camera.IsUpperStorey;

    public StoreySwitchService(ICameraMovementService camera, IInputService input, IUpdateService updateService) {
        _camera = camera;
        _input = input;
        _updateService = updateService;
        CanSwitch = Object.FindAnyObjectByType<Stairs>() != null;
        _updateService.Register(this);
    }

    public void Update() {
        if (_input.GetKeyDown(KeyCode.F)) {
            Switch();
        }
    }

    public void Switch() {
        if (CanSwitch) {
            _camera.ShowStorey(!IsUpperShown.Value);
        }
    }

    public void Dispose() {
        _updateService.Unregister(this);
    }
}
