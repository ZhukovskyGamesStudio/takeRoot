using System;
using UniRx;
using UnityEngine.UI;

public class OverlaysPresenter : IDisposable {
    private readonly OverlaysView _view;
    private readonly IOverlayService _overlayService;
    public ReactiveProperty<OverlayType> CurrentOverlay { get; private set; } = new ReactiveProperty<OverlayType>(OverlayType.None);

    private readonly IDisposable _raceSubscription;

    public OverlaysPresenter(OverlaysView view, IOverlayService overlayService, INetworkService network) {
        _view = view;
        _overlayService = overlayService;
        foreach (var kvp in _view.Toggles) {
            kvp.Value.isOn = false;
            kvp.Value.onValueChanged.AddListener(isOn => {
                if (isOn) {
                    CurrentOverlay.Value = kvp.Key;
                    _overlayService.ChangeOverlayTo(kvp.Key);
                } else {
                    if (CurrentOverlay.Value == kvp.Key) {
                        CurrentOverlay.Value = OverlayType.None;
                        _overlayService.ChangeOverlayTo(OverlayType.None);
                    }
                }
            });
        }

        _raceSubscription = network.MyRace.Subscribe(ShowTogglesOf);
    }

    // Провода внутри стен видят только роботы
    private void ShowTogglesOf(Race race) {
        if (_view.Toggles.TryGetValue(OverlayType.Electricity, out Toggle wires)) {
            wires.isOn &= race == Race.Robots;
            wires.gameObject.SetActive(race == Race.Robots);
        }
    }

    public void Dispose() {
        _raceSubscription.Dispose();
        CurrentOverlay?.Dispose();
    }
}