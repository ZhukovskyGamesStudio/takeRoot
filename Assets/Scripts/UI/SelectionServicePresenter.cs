using System;
using UniRx;

public class SelectionServicePresenter : IDisposable, IUpdatable {
    private readonly ISelectionService _selection;
    private readonly INetworkService _networkService;

    public ReactiveProperty<bool> SelectionEnabled;
    private InfoPanelView _infoPanelView;
    private SettlerInfoPanel _settlerPanel;

    public SelectionServicePresenter(InfoPanelView infoPanelView, SettlerInfoPanel settlerPanel,
        IJobCommandsInputHandlerService commandInputHandler, ISelectionService selection, IUpdateService updateService, INetworkService networkService) {
        _infoPanelView = infoPanelView;
        _settlerPanel = settlerPanel;
        _selection = selection;
        _networkService = networkService;
        SelectionEnabled = _selection.IsEnabled;
        commandInputHandler.PendingCommand.Subscribe(_ => SelectionEnabled.Value = commandInputHandler.PendingCommand.Value == JobType.None);
        selection.SelectedReactive.Subscribe(ShowPanel);
        updateService.Register(this);
    }

    private void ShowPanel(Selectable selectable) {
        if (selectable is SettlerSelectable) {
            var data = selectable.GetData(_networkService.MyRace.Value);
            if (data is AI.SettlerData settlerData) {
                _settlerPanel.gameObject.SetActive(true);
                _infoPanelView.gameObject.SetActive(false);
                _settlerPanel.SetData(settlerData, selectable.gameObject, Unselect);
            } else {
                _settlerPanel.gameObject.SetActive(false);
                _infoPanelView.gameObject.SetActive(true);
                _infoPanelView.SetData((InfoDataCombined)data);
            }
          
        } else if (selectable is CommandTargetSelectable or SwitchPanel or Survival.Sleeper or Survival.CreatureSelectable) {
            _settlerPanel.gameObject.SetActive(false);
            _infoPanelView.gameObject.SetActive(selectable != null);
            _infoPanelView.SetData((InfoDataCombined)selectable.GetData(_networkService.MyRace.Value));
        } else {
            _settlerPanel.gameObject.SetActive(false);
            _infoPanelView.gameObject.SetActive(false);
        }
    }

    public void Update() {
        if(_settlerPanel.gameObject.activeSelf) _settlerPanel.UpdateData();
        // Существо занято то одним, то другим, а пропав, уносит с собой и карточку
        if (_selection.SelectedReactive.Value is Survival.CreatureSelectable creature) {
            if (creature == null) {
                _selection.SelectedReactive.Value = null;
            } else if (creature.HasNews) {
                _infoPanelView.SetData((InfoDataCombined)creature.GetData(_networkService.MyRace.Value));
            }
        }
    }

    public void Unselect() {
        _settlerPanel.gameObject.SetActive(false);
        _selection.Unselect();
    }

    public void Dispose() {
        SelectionEnabled?.Dispose();
    }
}