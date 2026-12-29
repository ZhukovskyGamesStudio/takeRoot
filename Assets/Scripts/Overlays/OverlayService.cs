using System;
using System.Collections.Generic;
using LevelGeneration;
using UniRx;
using UnityEngine;

// Линзы видит только тот, кто их включил. Провода видят только роботы, воду все
public class OverlayService : IOverlayService, IUpdatable, IDisposable {
    private const float RefreshCooldown = 0.3f;

    private readonly IConfigsProvider _configs;
    private readonly IUpdateService _updateService;
    private readonly IFogOfWarService _fog;
    private readonly DistrictBuilder _district;
    private readonly IDisposable _raceSubscription;

    private readonly Dictionary<OverlayType, HouseLens> _lenses = new();
    private float _cooldown;

    public OverlayType Current { get; private set; }

    // На нарисованной карте города проводки и труб в домах нет
    public OverlayService(IConfigsProvider configs, IUpdateService updateService, INetworkService network, IFogOfWarService fog, DistrictBuilder district) {
        _configs = configs;
        _updateService = updateService;
        _fog = fog;
        _district = district;
        _updateService.Register(this);
        _raceSubscription = network.MyRace.Where(r => r != Race.Robots && Current == OverlayType.Electricity).Subscribe(_ => ChangeOverlayTo(OverlayType.None));
    }

    public void ChangeOverlayTo(OverlayType type) {
        if (_lenses.TryGetValue(Current, out HouseLens previous)) {
            previous.SetActive(false);
        }

        Current = type;
        if (type != OverlayType.None) {
            if (!_lenses.TryGetValue(type, out HouseLens lens)) {
                _lenses[type] = lens = CreateLens(type);
            }

            lens.SetActive(true);
        }
    }

    private HouseLens CreateLens(OverlayType type) {
        RectInt map = _configs.FogOfWarConfig.MapRect;
        if (type == OverlayType.Electricity) {
            return new WiresLens(_configs.WiresLensConfig, _fog, map, _district?.Wires ?? new List<HouseWires>(), _district?.PowerLines ?? new List<StreetLine>());
        }

        return new PipesLens(_configs.PipesLensConfig, _fog, map, _district?.Pipes ?? new List<HousePipes>(), _district?.WaterLines ?? new List<StreetLine>());
    }

    // Пока линза включена, поселенцы открывают новые комнаты
    public void Update() {
        if (!_lenses.TryGetValue(Current, out HouseLens lens)) {
            return;
        }

        _cooldown += Time.unscaledDeltaTime;
        if (_cooldown >= RefreshCooldown) {
            _cooldown = 0f;
            lens.Refresh();
        }
    }

    public void Dispose() {
        _raceSubscription.Dispose();
        _updateService.Unregister(this);
    }
}
