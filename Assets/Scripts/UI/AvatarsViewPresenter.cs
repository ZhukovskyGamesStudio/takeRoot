using System;
using System.Collections.Generic;
using UniRx;

public class AvatarsViewPresenter : IUpdatable, IDisposable {
    private AvatarsView _avatarsView;
    private ISettlersService _service;
    private IRaceService _raceService;
    private IUpdateService _updateService;
    private ISelectionService _selectionService;
    private ICameraMovementService _cameraService;
    private readonly IDisposable _raceSubscription;
    private int _shownCount;

    public AvatarsViewPresenter(AvatarsView view, ISettlersService settlersService, IRaceService raceService, IUpdateService updateService,
        ISelectionService selectionService, ICameraMovementService cameraService) {
        _avatarsView = view;
        _service = settlersService;
        _raceService = raceService;
        _updateService = updateService;
        _selectionService = selectionService;
        _cameraService = cameraService;

        _raceSubscription = _raceService.RaceReactive.Subscribe(InitSettlers);
        _updateService.Register(this);
    }

    private void InitSettlers(Race race) {
        List<AI.Settler> settlers = _service.MySettlers(race);
        _shownCount = settlers.Count;
        _avatarsView.InitSettlers(settlers, _selectionService.SelectSettler, FocusSettler);
    }

    private void FocusSettler(AI.Settler settler) {
        _cameraService.CenterOn(settler.transform.position);
    }

    public void Update() {
        // Поселенцы появляются позже интерфейса, приходят и гибнут
        if (_service.MySettlers(_raceService.RaceReactive.Value).Count != _shownCount) {
            InitSettlers(_raceService.RaceReactive.Value);
        }

        _avatarsView.UpdateSettlers();
    }

    public void Dispose() {
        _raceSubscription.Dispose();
        _updateService.Unregister(this);
    }
}