using System.Collections.Generic;
using System.Linq;
using GameResources;
using LevelGeneration;
using UnityEngine;

public class ConfigsProvider : IConfigsProvider {
    public List<FarmingPlantConfig> FarmingConfigs { get; set; }
    public List<BuildingRecipeConfig> BuildingsBlueprintsConfigs { get; set; }
    public ResourcesTable ResourcesTable { get; set; }
    public ResourcesConfig ResourcesConfig { get; set; }
    public BuildingsConfig BuildingsConfig { get; set; }
    public ResearchConfig ResearchConfig { get; set; }
    public TimeScaleConfig TimeScaleConfig { get; set; }
    public CameraMovementConfig CameraMovementConfig { get; set; }
    public WorldConfig WorldConfig { get; set; }
    public IngameTimeConfig IngameTimeConfig { get; set; }
    public List<OccurenceConfig> OccurenceConfigs { get; set; }
    public OccurenceMainConfig OccurenceMainConfig { get; set; }
    public FogOfWarConfig FogOfWarConfig { get; set; }
    public LevelGenerationConfig LevelGenerationConfig { get; set; }
    public LightingConfig LightingConfig { get; set; }
    public WiresLensConfig WiresLensConfig { get; set; }
    public PipesLensConfig PipesLensConfig { get; set; }
    public NetworksLensConfig NetworksLensConfig { get; set; }

    public Survival.SurvivalConfigs Survival { get; } = new();

    public ConfigsProvider() {
        CacheConfigs();
    }

    private void CacheConfigs() {
        FarmingConfigs = Resources.LoadAll<FarmingPlantConfig>("Configs/FarmingPlants").ToList();
        BuildingsBlueprintsConfigs = Resources.LoadAll<BuildingRecipeConfig>("Configs/BuildingRecipes").ToList();
        ResourcesTable = Resources.LoadAll<ResourcesTable>("Configs").FirstOrDefault();
        ResourcesConfig = Resources.LoadAll<ResourcesConfig>("Configs").FirstOrDefault();
        BuildingsConfig = Resources.LoadAll<BuildingsConfig>("Configs").FirstOrDefault();
        ResearchConfig = Resources.LoadAll<ResearchConfig>("Configs").FirstOrDefault();
        TimeScaleConfig = Resources.LoadAll<TimeScaleConfig>("Configs").FirstOrDefault();
        CameraMovementConfig = Resources.LoadAll<CameraMovementConfig>("Configs").FirstOrDefault();
        WorldConfig = Resources.LoadAll<WorldConfig>("Configs").FirstOrDefault();
        IngameTimeConfig = Resources.LoadAll<IngameTimeConfig>("Configs").FirstOrDefault();
        FogOfWarConfig = Resources.LoadAll<FogOfWarConfig>("Configs").FirstOrDefault();
        LevelGenerationConfig = Resources.LoadAll<LevelGenerationConfig>("Configs").FirstOrDefault();
        LightingConfig = Resources.LoadAll<LightingConfig>("Configs").FirstOrDefault();
        WiresLensConfig = Resources.LoadAll<WiresLensConfig>("Configs").FirstOrDefault();
        PipesLensConfig = Resources.LoadAll<PipesLensConfig>("Configs").FirstOrDefault();
        NetworksLensConfig = Resources.LoadAll<NetworksLensConfig>("Configs").FirstOrDefault();

        OccurenceMainConfig = Resources.LoadAll<OccurenceMainConfig>("Configs").FirstOrDefault();
        OccurenceConfigs = Resources.LoadAll<OccurenceConfig>("Configs/Occurencies").ToList();
    }
}