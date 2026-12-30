using System.Collections.Generic;
using GameResources;
using LevelGeneration;

public interface IConfigsProvider : IService {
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
    public FogOfWarConfig FogOfWarConfig { get; set; }
    public LevelGenerationConfig LevelGenerationConfig { get; set; }
    public LightingConfig LightingConfig { get; set; }
    public WiresLensConfig WiresLensConfig { get; set; }
    public PipesLensConfig PipesLensConfig { get; set; }
    public NetworksLensConfig NetworksLensConfig { get; set; }
    public List<OccurenceConfig> OccurenceConfigs { get; set; }
    
    public OccurenceMainConfig OccurenceMainConfig { get; set; }
    public Survival.SurvivalConfigs Survival { get; }
}