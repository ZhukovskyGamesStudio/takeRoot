using System;

public interface ICraftingService : IService {
    public CraftingStation GetCraftingStationWithJob();
    public CraftingStation GetCraftingStationWithAvailableCrafting(Race race, Func<CraftingStation, bool> isSuitable);
    public void AddCraftingStation(CraftingStation craftingStation);
    public void RemoveCraftingStation(CraftingStation craftingStation);
}