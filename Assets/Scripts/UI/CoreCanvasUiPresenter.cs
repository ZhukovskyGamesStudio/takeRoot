using System;
using UniRx;

public class CoreCanvasUiPresenter : IDisposable {
    private readonly CoreCanvasUi _view;
    private readonly IRaceService _raceService;
    private readonly IDisposable _raceSubscription;

    public CoreCanvasUiPresenter(CoreCanvasUi view, IRaceService raceService) {
        _view = view;
        _raceService = raceService;
        
        _raceSubscription = _raceService.RaceReactive.Subscribe(_view.InitRace);
    }

    public void Dispose() {
        _raceSubscription.Dispose();
    }
}
