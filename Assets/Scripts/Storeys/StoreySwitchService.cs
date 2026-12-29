using System;
using UniRx;
using UnityEngine;

// Какой этаж показывает камера. На игру не влияет: каждый игрок смотрит свой
public class StoreySwitchService : IStoreySwitchService, IUpdatable, IDisposable {
    private readonly ICameraMovementService _camera;
    private readonly IInputService _input;
    private readonly IUpdateService _updateService;

    public bool CanSwitch { get; }
    public IReadOnlyReactiveProperty<int> Storey => _camera.Storey;

    public StoreySwitchService(ICameraMovementService camera, IInputService input, IUpdateService updateService) {
        _camera = camera;
        _input = input;
        _updateService = updateService;
        CanSwitch = Storeys.Count > 1 || Storeys.HasBasements;
        _updateService.Register(this);
    }

    public void Update() {
        if (_input.GetKeyDown(KeyCode.F)) {
            Switch();
        }
    }

    public void Switch() {
        if (CanSwitch) {
            _camera.ShowStorey(Storeys.GetNext(Storey.Value));
        }
    }

    public void Dispose() {
        _updateService.Unregister(this);
    }
}
