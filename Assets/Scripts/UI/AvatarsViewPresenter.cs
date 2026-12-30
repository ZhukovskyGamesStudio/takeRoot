using System;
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
        _shownCount = ActiveObjects<AI.Settler>.All.Count;
        _avatarsView.InitSettlers(_service.MySettlers(race), _selectionService.SelectSettler, FocusSettler);
    }

    private void FocusSettler(AI.Settler settler) {
        _cameraService.CenterOn(settler.transform.position);
    }

    public void Update() {
        // Кто-то пришёл или погиб
        if (_shownCount != ActiveObjects<AI.Settler>.All.Count) {
            InitSettlers(_raceService.RaceReactive.Value);
        }

        _avatarsView.UpdateSettlers();
    }

    public void Dispose() {
        _raceSubscription.Dispose();
        _updateService.Unregister(this);
    }
}