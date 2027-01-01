using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Соло-игра: один человек по очереди играет за обоих игроков
public class PlayerSwitchService : IPlayerSwitchService, IUpdatable, IDisposable {
    private readonly INetworkService _network;
    private readonly ISelectionService _selection;
    private readonly IJobCommandsInputHandlerService _jobs;
    private readonly ICameraMovementService _camera;
    private readonly ISettlersService _settlers;
    private readonly IInputService _input;
    private readonly IUpdateService _updateService;
    private readonly IPartnerService _partner;

    private readonly Dictionary<Race, Vector2> _cameraPositions = new();

    private bool _hasShownOwn;

    public bool CanSwitch => DevFlags.IsFakeOnline && !_partner.IsArriving;
    public Race NextRace => _network.MyRace.Value.GetOther();

    public PlayerSwitchService(INetworkService network, ISelectionService selection, IJobCommandsInputHandlerService jobs,
        ICameraMovementService camera, ISettlersService settlers, IInputService input, IUpdateService updateService,
        IPartnerService partner) {
        _network = network;
        _selection = selection;
        _jobs = jobs;
        _camera = camera;
        _settlers = settlers;
        _input = input;
        _updateService = updateService;
        _partner = partner;
        _updateService.Register(this);
    }

    public void Update() {
        ShowOwnSettlers();
        if (_input.GetKeyDown(KeyCode.Tab)) {
            Switch();
        }
    }

    // Камера на сцене стоит у растений. Вдвоём второй игрок сразу видит своих, как только хост расставил поселенцев и пустил время
    private void ShowOwnSettlers() {
        if (!_hasShownOwn && Time.timeScale > 0f) {
            _hasShownOwn = true;
            if (!_network.IsHost) {
                MoveCamera(_network.MyRace.Value);
            }
        }
    }

    public void Switch() {
        if (CanSwitch) {
            ShowOther();
        }
    }

    public void ReturnToOwn() {
        if (_network.MyRace.Value != NetworkDataHolder.Instance.MainGameNetworkData.HostRace.Value) {
            ShowOther();
        }
    }

    private void ShowOther() {
        // Выделение и инструмент принадлежат прежнему игроку: сбрасываем, пока он ещё текущий
        _selection.Unselect();
        _jobs.OnJobChanged?.Invoke(JobType.None);
        _jobs.PendingCommand.Value = JobType.None;

        _cameraPositions[_network.MyRace.Value] = _camera.Position;
        _network.MyRace.Value = NextRace;
        MoveCamera(_network.MyRace.Value);
    }

    // У каждого игрока своя камера, при первом переключении показываем его поселенцев
    private void MoveCamera(Race race) {
        if (_cameraPositions.TryGetValue(race, out Vector2 position)) {
            _camera.CenterOn(position);
            return;
        }

        AI.Settler settler = _settlers.MySettlers(race).FirstOrDefault();
        if (settler != null) {
            _camera.CenterOn(settler.transform.position);
        }
    }

    public void Dispose() {
        _updateService.Unregister(this);
    }
}
