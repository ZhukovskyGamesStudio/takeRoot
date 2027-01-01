using System;
using System.Collections.Generic;
using System.Linq;
using GameResources;
using LevelGeneration;
using Survival;
using UnityEngine;

// Все настройки игры. Новый файл настроек добавляется одной строкой в конструкторе
public class ConfigsProvider : IConfigsProvider {
    private const string Root = "Configs";

    private readonly Dictionary<Type, ScriptableObject> _single = new();
    private readonly Dictionary<Type, object> _lists = new();

    public ConfigsProvider() {
        AddAll<FarmingPlantConfig>("FarmingPlants");
        AddAll<BuildingRecipeConfig>("BuildingRecipes");
        AddAll<OccurenceConfig>("Occurencies");
        AddAll<CreatureConfig>("Creatures");

        Add<ResourcesTable>();
        Add<ResourcesConfig>();
        Add<BuildingsConfig>();
        Add<ResearchConfig>();
        Add<TimeScaleConfig>();
        Add<CameraMovementConfig>();
        Add<WorldConfig>();
        Add<IngameTimeConfig>();
        Add<FogOfWarConfig>();
        Add<LevelGenerationConfig>();
        Add<LightingConfig>();
        Add<WiresLensConfig>();
        Add<PipesLensConfig>();
        Add<NetworksLensConfig>();
        Add<OccurenceMainConfig>();
        Add<GuideConfig>();

        AddSurvival<ClimateConfig>();
        AddSurvival<WeatherConfig>();
        AddSurvival<FilthConfig>();
        AddSurvival<MoodConfig>();
        AddSurvival<LootConfig>();
        AddSurvival<CityDecayConfig>();
        AddSurvival<PopulationConfig>();
        AddSurvival<CrowdConfig>();
        AddSurvival<AnomalyConfig>();
        AddSurvival<SurvivalUiConfig>();
        AddSurvival<GoalsConfig>();
    }

    public T Get<T>() where T : ScriptableObject => (T)_single[typeof(T)];

    public List<T> GetAll<T>() where T : ScriptableObject => (List<T>)_lists[typeof(T)];

    private void Add<T>() where T : ScriptableObject {
        _single[typeof(T)] = Resources.LoadAll<T>(Root).FirstOrDefault();
    }

    private void AddAll<T>(string folder) where T : ScriptableObject {
        _lists[typeof(T)] = Resources.LoadAll<T>($"{Root}/{folder}").ToList();
    }

    // Без файла работают значения по умолчанию из кода
    private void AddSurvival<T>() where T : ScriptableObject {
        T config = Resources.Load<T>($"{Root}/Survival/{typeof(T).Name}");
        _single[typeof(T)] = config != null ? config : ScriptableObject.CreateInstance<T>();
    }
}
