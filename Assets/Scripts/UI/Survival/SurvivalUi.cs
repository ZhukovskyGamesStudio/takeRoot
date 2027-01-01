using UnityEngine;

namespace Survival {
    // Собирает интерфейс выживания. Всё здесь видит только сам игрок, по сети ничего не идёт, кроме приказов самих сервисов
    public class SurvivalUi {
        private readonly CodeBase.Services.ServiceLocator _services;
        private readonly CoreCanvasUi _canvas;
        private readonly SurvivalUiConfig _config;

        public SurvivalUi(CodeBase.Services.ServiceLocator services, CoreCanvasUi canvas, SurvivalUiConfig config) {
            _services = services;
            _canvas = canvas;
            _config = config;
        }

        public void Init() {
            AddLenses();
            NameLensButtons();
            MoodConfig mood = Single<IConfigsProvider>().Get<MoodConfig>();
            new StoveWarning(Single<IWarningsService>(), Single<IResourceManager>());
            new JellyWarning(Single<IWarningsService>(), Single<ArtifactService>(), Single<IResourceManager>(), Single<IStorageService>());
            new SurvivalWarnings(Single<IWarningsService>(), Single<INotificationsService>(), Single<IHealthService>(), Single<IMoodService>(), mood, Single<IGoalService>(), Single<IPopulationService>());

            SurvivalUiView view = Object.Instantiate(_config.View, _canvas.transform, false);
            // Под панелями и всплывающими окнами игры, а подсказка над всеми
            view.transform.SetSiblingIndex(_canvas.PanelsView.transform.GetSiblingIndex());
            view.Hint.transform.SetParent(_canvas.transform, false);

            IUpdateService update = Single<IUpdateService>();
            new WeatherPresenter(view.Weather, _config, Single<IWeatherService>(), Single<ICityDecayService>(), Single<ICrowdService>(), Single<IShelterService>(), Single<INetworkService>(), update);
            IConfigsProvider configs = Single<IConfigsProvider>();
            GoalPing ping = GoalPing.Create(configs.Get<FogOfWarConfig>().ExploreMarkPrefab.sprite, configs.Get<DenConfig>().MarkMaterial);
            new GoalsPresenter(view.Goals, _config, Single<IGoalService>(), Single<INetworkService>(), Single<ICameraMovementService>(), ping, update);
            new MoodPresenter(view.Mood, _config, mood, Single<IMoodService>(), Single<IHealthService>(), Single<IWoundService>(), Single<ITraitService>(), Single<ISelectionService>(), Single<INetworkService>(), update);
            new RoomCardPresenter(view.RoomCard, _config, new RoomHighlight(_config.LensMaterial, Single<IFogOfWarService>()), Single<IRoomService>(), Single<IClimateService>(), Single<IInputService>(),
                Single<ISelectionService>(), Single<INetworkService>(), Single<IFogOfWarService>(), Single<IOverlayService>(), Single<IDenService>(), Single<IAnomalyService>(), _canvas.PanelTogglesView.Toggles.Values, update);
            new WorkTablePresenter(view.WorkTable, _config, mood, _canvas.PanelTogglesView.Toggles[PanelType.Priorities], Single<IWorkPriorityService>(), Single<IMoodService>(), Single<ISettlersService>(),
                Single<ISelectionService>(), Single<INetworkService>(), Single<ICameraMovementService>(), update);
            new ClimateLegendPresenter(view.Legend, _config, Single<IOverlayService>(), Single<IWeatherService>(), update);
        }

        // Мелкие значки линз без слов не прочесть
        private void NameLensButtons() {
            foreach ((OverlayType type, UnityEngine.UI.Toggle toggle) in _canvas.OverlaysView.Toggles) {
                toggle.gameObject.AddComponent<HintTarget>().Set(Localization.Get(type switch {
                    OverlayType.Electricity => "Показать провода",
                    OverlayType.Plumbing => "Показать водопровод",
                    OverlayType.Heating => "Показать отопление",
                    OverlayType.Sewer => "Показать стоки",
                    OverlayType.Gas => "Показать газ",
                    OverlayType.Telecom => "Показать связь",
                    OverlayType.Temperature => "Температура комнат: где тепло растениям, где прохладно роботам",
                    _ => "Влажность комнат: где сыро растениям, где сухо роботам"
                }));
            }
        }

        private void AddLenses() {
            IOverlayService overlays = Single<IOverlayService>();
            IClimateService climate = Single<IClimateService>();
            RectInt map = Single<IConfigsProvider>().Get<FogOfWarConfig>().MapRect;
            overlays.AddLens(OverlayType.Temperature, new ClimateLens("TemperatureLens", _config, _config.Temperature, Single<IRoomService>(), Single<IFogOfWarService>(), map, climate.GetTemperature,
                v => v.ToDegrees(), (c, v) => c.GetTemperature(v) == ComfortLevel.Good));
            overlays.AddLens(OverlayType.Humidity, new ClimateLens("HumidityLens", _config, _config.Humidity, Single<IRoomService>(), Single<IFogOfWarService>(), map, climate.GetHumidity,
                v => Mathf.RoundToInt(v) + "%", (c, v) => c.GetHumidity(v) == ComfortLevel.Good));
        }

        private TService Single<TService>() where TService : IService => _services.Single<TService>();
    }
}
