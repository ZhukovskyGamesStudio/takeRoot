using System;
using System.Collections.Generic;
using LevelGeneration;
using UniRx;
using UnityEngine;

// Линзы видит только тот, кто их включил. Провода видят роботы
public class OverlayService : IOverlayService, IUpdatable, IDisposable {
    private const float RefreshCooldown = 0.3f;

    private readonly IConfigsProvider _configs;
    private readonly IUpdateService _updateService;
    private readonly IFogOfWarService _fog;
    private readonly DistrictBuilder _district;
    private readonly IDisposable _raceSubscription;

    private WiresLens _wires;
    private float _cooldown;

    // На нарисованной карте города проводки в домах нет
    public OverlayService(IConfigsProvider configs, IUpdateService updateService, INetworkService network, IFogOfWarService fog, DistrictBuilder district) {
        _configs = configs;
        _updateService = updateService;
        _fog = fog;
        _district = district;
        _updateService.Register(this);
        _raceSubscription = network.MyRace.Where(r => r != Race.Robots).Subscribe(_ => ShowWires(false));
    }

    public void ChangeOverlayTo(OverlayType type) => ShowWires(type == OverlayType.Electricity);

    private void ShowWires(bool isShown) {
        if (isShown && _wires == null) {
            IEnumerable<HouseWires> houses = _district?.Wires ?? new List<HouseWires>();
            IEnumerable<PowerLine> street = _district?.PowerLines ?? new List<PowerLine>();
            _wires = new WiresLens(_configs.WiresLensConfig, _fog, _configs.FogOfWarConfig.MapRect, houses, street);
        }

        _wires?.SetActive(isShown);
    }

    // Пока линза включена, поселенцы открывают новые комнаты
    public void Update() {
        if (_wires is not { IsActive: true }) {
            return;
        }

        _cooldown += Time.unscaledDeltaTime;
        if (_cooldown >= RefreshCooldown) {
            _cooldown = 0f;
            _wires.Refresh();
        }
    }

    public void Dispose() {
        _raceSubscription.Dispose();
        _updateService.Unregister(this);
    }
}
