using System;
using CodeBase.Services;
using Cysharp.Threading.Tasks;
using Settlers.UI.Commands;
using Survival;
using UnityEngine;

public class CoreEntryPoint : EntryPointBase {
    [Header("Views"), SerializeField]
    private CommandView _commandView;

    [SerializeField]
    private InfoPanelView _infoPanelView;

    [SerializeField]
    private BuildingsPanelView _buildingsPanelView;

    [SerializeField]
    private SettlerInfoPanel _settlerPanel;

    [SerializeField]
    private TimeStatusUI _timeStatusView;

    [Space, SerializeField]
    private CoreCanvasUi _coreCanvasUi;

    [SerializeField]
    private InGameDaynightLightView _globalDaynightLight;

    [SerializeField]
    private NetworkDataHolder _networkDataHolderPrefab;
    
    [SerializeField]
    private TacticalView _tacticalView;

    [SerializeField]
    private CursorIcon _cursorIcon;

    private ServiceLocator _services;

    private void Awake() {
        if (TrySwitchToLoading()) {
            return;
        }

        IUpdateService updateService = GetComponent<IUpdateService>();
        ICoroutineRunner coroutineRunner = GetComponent<ICoroutineRunner>();
        MapFromSceneObjects map = GetComponent<MapFromSceneObjects>();
        ServiceLocatorLoader_Main loader = new(updateService, coroutineRunner, _coreCanvasUi, map, _buildingsPanelView, _globalDaynightLight,
            _networkDataHolderPrefab, _cursorIcon);

        loader.RegisterServices();
        _services = ServiceLocator.Container;

        Single<IDataProvider>().WorldResourcesData = new WorldResourcesData();
        Single<IDataProvider>().CreaturesData = new CreaturesData();

        InitPresenters();
        loader.Survival.InitPresenters(_coreCanvasUi);
        new GuideUi(_services, _coreCanvasUi).Init();
    }

    protected override void OnNetworkPostSpawn() {
        base.OnNetworkPostSpawn();
        if (Single<INetworkService>().IsHost) {
            GenerateLevel().Forget();
        } else {
            Single<ILevelGenerationService>().Join(destroyCancellationToken).Forget();
        }
    }

    private async UniTask GenerateLevel() {
        await Single<ILevelGenerationService>().Generate();
    }

    private void InitPresenters() {
        CoreCanvasUiPresenter coreCanvasUiPresenter = new(_coreCanvasUi, Single<IRaceService>());

        CommandPresenter commandPresenter = new(_commandView, Single<IJobCommandsInputHandlerService>(), Single<ICursorService>());

        OverlaysPresenter overlaysPresenter = new OverlaysPresenter(_coreCanvasUi.OverlaysView, Single<IOverlayService>(), Single<INetworkService>());

        SelectionServicePresenter selectionPresenter = new(_infoPanelView, _settlerPanel, Single<IJobCommandsInputHandlerService>(),
            Single<ISelectionService>(), Single<IUpdateService>(), Single<INetworkService>());
        AvatarsViewPresenter avatarsPresenter = new(_coreCanvasUi.AvatarsView, Single<ISettlersService>(), Single<IRaceService>(),
            Single<IUpdateService>(), Single<ISelectionService>(), Single<ICameraMovementService>());

        PanelsPresenter panelsPresenter = new(_coreCanvasUi.PanelTogglesView, _coreCanvasUi.PanelsView, Single<ISelectionService>(),
            Single<INetworkService>(), Single<IResearchService>(), _buildingsPanelView, _coreCanvasUi.ResearchPanelView, _infoPanelView);

        ResourcesViewPresenter resorcesPresenter = new(_coreCanvasUi.ResourcesView, Single<IResourceManager>(), Single<IUpdateService>());

        ResearchViewPresenter researchPresenter = new(_coreCanvasUi.ResearchPanelView, Single<IResearchService>(), Single<INetworkService>());

        FarmingViewPresenter farmingPresenter = new(_coreCanvasUi.FarmingPanelView, Single<IFarmingService>(), Single<ICursorService>());

        NotificationsPresenter notificationsPresenter = new(_coreCanvasUi.NotificationsView, Single<INotificationsService>(), Single<ICameraMovementService>());

        TimeStatusPresenter timeStatusPresenter = new(_timeStatusView, Single<ITimeScaleService>(), Single<IIngameTimeService>());

        TacticalPresenter tacticalPresenter = new TacticalPresenter(_tacticalView,
            Single<ISelectionService>(), Single<ITacticalService>(), Single<INetworkService>(),
            Single<IExplorationService>(), Single<IHouseSwitchService>());
    }

    private TService Single<TService>() where TService : IService {
        return _services.Single<TService>();
    }
}