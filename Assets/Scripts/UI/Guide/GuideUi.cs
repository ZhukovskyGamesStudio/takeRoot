using UnityEngine;

namespace Survival {
    // Собирает справочник и вешает его на кнопку в меню
    public class GuideUi {
        private readonly CodeBase.Services.ServiceLocator _services;
        private readonly CoreCanvasUi _canvas;

        public GuideUi(CodeBase.Services.ServiceLocator services, CoreCanvasUi canvas) {
            _services = services;
            _canvas = canvas;
        }

        public void Init() {
            IConfigsProvider configs = Single<IConfigsProvider>();
            GuideConfig config = configs.Get<GuideConfig>();
            GuideCatalog catalog = new(configs);
            GuideValues values = new(configs.GetAll<CreatureConfig>(), configs.GetAll<FarmingPlantConfig>(), configs.Get<MoodConfig>(), configs.Get<ClimateConfig>(), configs.Get<WeatherConfig>(), configs.Get<CityDecayConfig>(), configs.Get<PopulationConfig>(),
                configs.Get<CrowdConfig>(), configs.Get<AnomalyConfig>(), configs.Get<LootConfig>(), configs.Get<IngameTimeConfig>());
            GuideBook book = new(config, configs.Get<SurvivalUiConfig>(), catalog, values);

            GuideView view = Object.Instantiate(config.View, _canvas.transform, false);
            GuideFinder finder = new(book, catalog, Single<IAnomalyService>(), Single<IFogOfWarService>(), _canvas.transform, view.PickArea);
            GuidePresenter presenter = new(view, book, finder, Single<IInputService>(), Single<IUpdateService>());
            _canvas.GuideButton.onClick.AddListener(() => {
                _canvas.MenuToggle.isOn = false;
                presenter.Open();
            });
        }

        private TService Single<TService>() where TService : IService => _services.Single<TService>();
    }
}
