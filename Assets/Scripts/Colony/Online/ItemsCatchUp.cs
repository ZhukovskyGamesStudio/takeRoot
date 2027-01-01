using GameResources;
using Survival;

// Предметы и поселенцы рассказывают о себе разовыми сообщениями. Вернувшийся игрок их не слышал, поэтому каждый умеет пересказать себя целиком
public static class ItemsCatchUp {
    public static void Register(ISharingService sharing) {
        BuildingBlueprint.RegisterCatchUp(sharing);
        CommandTarget.RegisterCatchUp(sharing);
        Health.RegisterCatchUp(sharing);
        BrokenDoorway.RegisterCatchUp(sharing);
        WaterLevel.RegisterCatchUp(sharing);
        ElectricityLevel.RegisterCatchUp(sharing);
        DirectChargeCable.RegisterCatchUp(sharing);
        FarmingPlot.RegisterCatchUp(sharing);
        CraftingStation.RegisterCatchUp(sharing);
        Storage.RegisterCatchUp(sharing);
        Resource.RegisterCatchUp(sharing);
        TimeMachine.RegisterCatchUp(sharing);
        Gravestone.RegisterCatchUp(sharing);
        AI.Settler.RegisterCatchUp(sharing);
        AI.ResourceCarrier.RegisterCatchUp(sharing);
        WorkerAnimator.RegisterCatchUp(sharing);
    }
}
