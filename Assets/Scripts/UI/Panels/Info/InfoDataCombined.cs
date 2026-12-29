using System.Collections.Generic;

public class InfoDataCombined {
    public MainInfoData MainInfoData;
    public StorageData StorageData;
    public ProgressData ProgressData;
    public BuildingBlueprint Blueprint;
    public CraftingStationData CraftingStation;
    public FarmingPlot FarmingPlot;
    public IReadOnlyList<IHouseSwitch> Switches;
    public bool IsResearchStation;
}