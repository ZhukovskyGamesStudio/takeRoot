using System;
using UniRx;

public class AvatarsViewPresenter : IUpdatable, IDisposable {
    private AvatarsView _avatarsView;
    private ISettlersService _service;
    private IRaceService _raceService;
    private IUpdateService _updateService;
    private ISelectionService _selectionService;
    private ICameraMovementService _cameraService;

    public AvatarsViewPresenter(AvatarsView view, ISettlersService settlersService, IRaceService raceService, IUpdateService updateService,
        ISelectionService selectionService, ICameraMovementService cameraService) {
        _avatarsView = view;
        _service = settlersService;
        _raceService = raceService;
        _updateService = updateService;
        _selectionService = selectionService;
        _cameraService = cameraService;

        _raceService.RaceReactive.Subscribe(OnRaceChangeFromAdmin);

        InitSettlers(_raceService.RaceReactive.Value);
        _updateService.Register(this);
    }

    private void OnRaceChangeFromAdmin(Race observer) {
        InitSettlers(observer);
    }

    private void InitSettlers(Race race) {
        _avatarsView.InitSettlers(_service.MySettlers(race), _selectionService.SelectSettler, FocusSettler);
    }

    private void FocusSettler(AI.Settler settler) {
        _cameraService.CenterOn(settler.transform.position);
    }

    public void Update() {
        _avatarsView.UpdateSettlers();
    }

    public void Dispose() {
        _updateService.Unregister(this);
    }
}