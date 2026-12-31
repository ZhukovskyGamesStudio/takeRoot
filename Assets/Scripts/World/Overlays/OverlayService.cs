using System;
using System.Collections.Generic;
using LevelGeneration;
using UniRx;
using UnityEngine;

// Линзы видит только тот, кто их включил. Провода видят только роботы, остальное все
public class OverlayService : IOverlayService, IUpdatable, IDisposable {
    private const float RefreshCooldown = 0.3f;

    private readonly NetworksLensConfig _networks;
    private readonly WiresLensConfig _wires;
    private readonly PipesLensConfig _pipes;
    private readonly RectInt _map;
    private readonly IUpdateService _updateService;
    private readonly IFogOfWarService _fog;
    private readonly IBuiltDistrict _district;
    private readonly ICameraMovementService _camera;
    private readonly IDisposable _raceSubscription;

    private readonly Dictionary<OverlayType, ILens> _lenses = new();
    private float _cooldown;

    public OverlayType Current { get; private set; }

    // На нарисованной карте города проводки и труб в домах нет
    public OverlayService(NetworksLensConfig networks, WiresLensConfig wires, PipesLensConfig pipes, RectInt map, IUpdateService updateService,
        IPlayerService player, IFogOfWarService fog, ICameraMovementService camera, IBuiltDistrict district) {
        _networks = networks;
        _wires = wires;
        _pipes = pipes;
        _map = map;
        _updateService = updateService;
        _fog = fog;
        _camera = camera;
        _district = district;
        _updateService.Register(this);
        _raceSubscription = player.MyRace.Where(r => r != Race.Robots && Current == OverlayType.Electricity).Subscribe(_ => ChangeOverlayTo(OverlayType.None));
    }

    public void ChangeOverlayTo(OverlayType type) {
        if (_lenses.TryGetValue(Current, out ILens previous)) {
            previous.SetActive(false);
        }

        Current = type;
        if (type != OverlayType.None) {
            if (!_lenses.TryGetValue(type, out ILens lens)) {
                _lenses[type] = lens = CreateLens(type);
            }

            lens.SetFar(_camera.IsFar.Value);
            lens.SetActive(true);
        }
    }

    public void AddLens(OverlayType type, ILens lens) {
        _lenses[type] = lens;
    }

    private HouseLens CreateLens(OverlayType type) {
        DistrictUtilities utilities = _district?.Utilities;
        List<StreetLine> none = new();
        return type switch {
            OverlayType.Electricity => new WiresLens(_wires, _networks, _fog, _map, _district?.Wires ?? new List<HouseWires>(), _district?.PowerLines ?? none, utilities),
            OverlayType.Plumbing => new PipesLens(_pipes, _networks, _fog, _map, _district?.Pipes ?? new List<HousePipes>(), _district?.WaterLines ?? none, utilities),
            OverlayType.Heating => CreateNetworkLens(NetworkKind.Heat),
            OverlayType.Sewer => CreateNetworkLens(NetworkKind.Sewer, NetworkKind.Storm),
            OverlayType.Gas => CreateNetworkLens(NetworkKind.Gas),
            OverlayType.Telecom => new TelecomLens(_networks, _fog, _map, _district?.Networks ?? new List<HouseNetworkStorey>(), utilities),
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, null)
        };

        NetworkLens CreateNetworkLens(params NetworkKind[] kinds) => new(type + "Lens", _networks, _fog, _map, _district?.Networks ?? new List<HouseNetworkStorey>(), utilities, kinds);
    }

    // Пока линза включена, поселенцы открывают новые комнаты
    public void Update() {
        if (!_lenses.TryGetValue(Current, out ILens lens)) {
            return;
        }

        lens.SetFar(_camera.IsFar.Value);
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
