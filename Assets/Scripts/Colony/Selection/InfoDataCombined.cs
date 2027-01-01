using System.Collections.Generic;

public class InfoDataCombined {
    public MainInfoData MainInfoData;
    public StorageData StorageData;

    // Ящик, который настраивают игроки
    public Storage SharedStorage;
    public ProgressData ProgressData;
    public BuildingBlueprint Blueprint;
    public CraftingStationData CraftingStation;
    public FarmingPlot FarmingPlot;
    public IReadOnlyList<IHouseSwitch> Switches;
    public bool IsResearchStation;

    // Построена поселенцами: что это, читали в меню стройки
    public bool IsBuilt;
}