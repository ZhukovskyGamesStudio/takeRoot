using System;
using System.Collections.Generic;
using System.Linq;
using CodeBase.Services;
using Settlers.Crafting;
using Unity.Netcode;
using UnityEngine;

public class CraftingStation : NetworkBehaviour, IWorkplace {
    [field: SerializeField]
    public CraftingStationData StationData { get; private set; }

    [SerializeField]
    private Progress _progressData;

    [SerializeField]
    private Storage _storage;

    [HideInInspector]
    public Dictionary<ResourceType, int> ReservedRequiredResources;

    [HideInInspector]
    public AYellowpaper.SerializedCollections.SerializedDictionary<Race, AI.Settler> Crafters = new();

    public Vector3? HaulInteractPos => _gridObject.GetNeighborFreeTile();

    //[HideInInspector]
    public List<Transform> InteractPos = new List<Transform>(2);

    public Vector3 GetInteractPos(Race race) => GetInteractPoint(race).position;

    // Первая точка для роботов, вторая для растений. У мелких станций точка одна на всех
    private Transform GetInteractPoint(Race race) => InteractPos[race == Race.Plants && InteractPos.Count > 1 ? 1 : 0];

    private ICraftingService _craftingService;
    private IResourceManager _resourceManager;
    private GridObject _gridObject;
    private Survival.IStationProject _project;

    public override void OnNetworkSpawn() {
        base.OnNetworkSpawn();
        _resourceManager = ServiceLocator.Container.Single<IResourceManager>();
        _craftingService = ServiceLocator.Container.Single<ICraftingService>();
        _gridObject = GetComponent<GridObject>();
        _project = GetComponent<Survival.IStationProject>();
        _gridObject.UpdatePosition();
        _craftingService.AddCraftingStation(this);
        ActiveObjects<CraftingStation>.Add(this);
        Crafters = new() {
            { Race.Plants, null },
            { Race.Robots, null }
        };
        ReservedRequiredResources = new Dictionary<ResourceType, int>();
        foreach (ResourceType type in (ResourceType[])Enum.GetValues(typeof(ResourceType))) {
            if (type == ResourceType.None) {
                continue;
            }

            ReservedRequiredResources[type] = 0;
        }

        StationData.Init(this);
    }

    public override void OnNetworkDespawn() {
        base.OnNetworkDespawn();
        _craftingService.RemoveCraftingStation(this);
        ActiveObjects<CraftingStation>.Remove(this);
    }

    public IEnumerable<(Transform point, RaceFlags races)> GetWorkplaces() {
        yield return (GetInteractPoint(Race.Robots), RaceFlags.Robots);
        yield return (GetInteractPoint(Race.Plants), RaceFlags.Plants);
    }

    public ResourceType GetRequiredResource() {
        foreach (ResourceType type in (ResourceType[])Enum.GetValues(typeof(ResourceType))) {
            if (type == ResourceType.None) {
                continue;
            }

            var amount = StationData.RequiredResources[type] - ReservedRequiredResources[type] - StationData.ResourceStorage[type];

            if (amount > 0) {
                return type;
            }
        }

        return ResourceType.None;
    }

    public void StoreResource(ResourceType type, int amount) {
        StationData.ResourceStorage[type] += amount;
        ReservedRequiredResources[type] -= amount;

        SetResourceClientRpc(type, StationData.ResourceStorage[type]);
    }

    [ClientRpc]
    private void SetResourceClientRpc(ResourceType type, int amount) => SetResource(type, amount);

    private void SetResource(ResourceType type, int amount) {
        StationData.ResourceStorage[type] = amount;
        List<ResourceData> cells = _storage.StorageData.Resources;
        ResourceData cell = cells.FirstOrDefault(r => r.ResourceType == type) ?? cells.FirstOrDefault(r => r.ResourceType == ResourceType.None);
        if (cell == null) {
            return;
        }

        cell.ResourceType = amount == 0 ? ResourceType.None : type;
        cell.Amount = amount;
    }

    // Своему делу станции нужны материалы не по рецепту
    public void SetRequired(IEnumerable<ResourceData> cost) {
        Dictionary<ResourceType, int> before = new(StationData.RequiredResources);
        foreach (ResourceType type in before.Keys) {
            StationData.RequiredResources[type] = 0;
        }

        foreach (ResourceData item in cost) {
            StationData.RequiredResources[item.ResourceType] = item.Amount;
        }

        SyncRequired(before);
    }

    private void SyncRequired(Dictionary<ResourceType, int> before) {
        foreach ((ResourceType type, int amount) in before) {
            if (StationData.RequiredResources[type] != amount) {
                SetRequiredClientRpc(type, StationData.RequiredResources[type]);
            }
        }
    }

    [ClientRpc]
    private void SetRequiredClientRpc(ResourceType type, int amount) {
        StationData.RequiredResources[type] = amount;
    }

    public bool HasRequired => StationData.RequiredResources.All(r => StationData.ResourceStorage[r.Key] >= r.Value);

    public void ConsumeRequired() {
        foreach ((ResourceType type, int amount) in StationData.RequiredResources.Where(r => r.Value > 0).ToList()) {
            SetRequiredClientRpc(type, 0);
            SetResourceClientRpc(type, StationData.ResourceStorage[type] - amount);
        }
    }

    public bool NeedsWater => _project is { NeedsWater: true };

    public bool CanCraft() {
        if (_project != null) {
            return _project.CanWork;
        }

        if (!IsReadyToCraft(StationData.CurrentRecipe)) {
            PickNewRecipe();
        }

        return StationData.CurrentRecipe != null;
    }

    private bool IsReadyToCraft(CraftingRecipeConfig recipe) {
        return recipe != null && StationData.RecipesToCraft[recipe.ResultingResource.ResourceType] > 0 &&
               recipe.RequiredResources.All(r => StationData.ResourceStorage[r.ResourceType] >= r.Amount);
    }

    public void Craft() {
        if (!CanCraft()) {
            return;
        }

        Survival.WorkHeat.Mark(this);
        if (_project != null) {
            _project.Work();
            return;
        }

        StationData.CurrentRecipeCraftingPoints++;
        UpdateCraftingPoints();

        if (StationData.CurrentRecipe.CraftingPoints == StationData.CurrentRecipeCraftingPoints) {
            CraftResource();
            PickNewRecipe();
        }

        SyncCraftingPointsClientRpc(StationData.CurrentRecipeCraftingPoints);
    }

    private void UpdateCraftingPoints() {
        _progressData.ProgressData.Progress.Value = StationData.CurrentRecipeCraftingPoints;
    }

    [ClientRpc]
    private void SyncCraftingPointsClientRpc(int points) => SetCraftingPoints(points);

    private void SetCraftingPoints(int points) {
        StationData.CurrentRecipeCraftingPoints = points;
        _progressData.ProgressData.Progress.Value = points;
    }

    private void CraftResource() {
        var resource = StationData.CurrentRecipe.ResultingResource;
        foreach (ResourceData requiredResources in StationData.CurrentRecipe.RequiredResources) {
            StationData.ResourceStorage[requiredResources.ResourceType] -= requiredResources.Amount;
            SetRequiredClientRpc(requiredResources.ResourceType, StationData.RequiredResources[requiredResources.ResourceType] - requiredResources.Amount);
            SetResourceClientRpc(requiredResources.ResourceType, StationData.ResourceStorage[requiredResources.ResourceType]);
        }

        _resourceManager.SpawnResource(InteractPos[0].position, StationData.CurrentRecipe.ResultingResource.ResourceType,
            StationData.CurrentRecipe.ResultingResource.Amount);
        StationData.CurrentRecipeCraftingPoints = 0;
        StationData.CurrentRecipe = null;
        SetProgressDataClientRpc(false, _progressData.ProgressData.Needed, _progressData.ProgressData.Title);
        _progressData.ProgressData.Progress.Value = 0;
        SyncCraftingPointsClientRpc(StationData.CurrentRecipeCraftingPoints);

        StationData.RecipesToCraft[resource.ResourceType]--;
        SetRecipeAmountClientRpc(resource.ResourceType, StationData.RecipesToCraft[resource.ResourceType]);
    }

    private void PickNewRecipe() {
        CraftingRecipeConfig nextRecipe = StationData.AvailableCraftingRecipes.FirstOrDefault(IsReadyToCraft);
        if (StationData.CurrentRecipe == nextRecipe) {
            return;
        }

        StationData.CurrentRecipe = nextRecipe;
        StationData.CurrentRecipeCraftingPoints = 0;
        SyncCraftingPointsClientRpc(0);
        if (nextRecipe != null) {
            SetProgressDataClientRpc(true, nextRecipe.CraftingPoints, nextRecipe.MainInfo.Name);
        } else {
            SetProgressDataClientRpc(false, _progressData.ProgressData.Needed, _progressData.ProgressData.Title);
        }
    }

    [ClientRpc]
    private void SetProgressDataClientRpc(bool info, int needed, string title) => SetProgressData(info, needed, title);

    private void SetProgressData(bool info, int needed, string title) {
        _progressData.ProgressData.InfoViewEnabled = info;
        _progressData.ProgressData.Needed = needed;
        _progressData.ProgressData.Title = title;
    }

    public static void RegisterCatchUp(ISharingService sharing) {
        sharing.CatchUpEach<CraftingStation>("crafting stations", _ => true, (writer, station) => station.Write(writer), (reader, station) => station.Read(reader));
    }

    private void Write(SharedWriter writer) {
        WriteAmounts(writer, StationData.RecipesToCraft);
        WriteAmounts(writer, StationData.RequiredResources);
        WriteAmounts(writer, StationData.ResourceStorage);
        writer.Write(StationData.CurrentRecipeCraftingPoints);
        ProgressData progress = _progressData.ProgressData;
        writer.Write(progress.InfoViewEnabled);
        writer.Write(progress.Needed);
        writer.Write(progress.Title ?? string.Empty);
    }

    private static void WriteAmounts(SharedWriter writer, IEnumerable<KeyValuePair<ResourceType, int>> amounts) {
        List<KeyValuePair<ResourceType, int>> present = amounts.Where(a => a.Value != 0).ToList();
        writer.Write((byte)present.Count);
        foreach ((ResourceType type, int amount) in present) {
            writer.Write((int)type);
            writer.Write(amount);
        }
    }

    private void Read(SharedReader reader) {
        ReadAmounts(reader, (type, amount) => StationData.RecipesToCraft[type] = amount);
        ReadAmounts(reader, (type, amount) => StationData.RequiredResources[type] = amount);
        ReadAmounts(reader, SetResource);
        SetCraftingPoints(reader.ReadInt32());
        SetProgressData(reader.ReadBoolean(), reader.ReadInt32(), reader.ReadString());
    }

    private static void ReadAmounts(SharedReader reader, Action<ResourceType, int> set) {
        for (int i = reader.ReadByte(); i > 0; i--) {
            set((ResourceType)reader.ReadInt32(), reader.ReadInt32());
        }
    }

    public void AddRecipe(ResourceType recipeRes) {
        AddRecipeServerRpc(recipeRes);
    }

    [ServerRpc(RequireOwnership = false)]
    private void AddRecipeServerRpc(ResourceType recipeRes) {
        Dictionary<ResourceType, int> before = new(StationData.RequiredResources);
        StationData.AddRecipe(recipeRes);
        SyncRequired(before);
        SetRecipeAmountClientRpc(recipeRes, StationData.RecipesToCraft[recipeRes]);
    }

    public void RemoveRecipe(ResourceType recipeRes) {
        RemoveRecipeServerRpc(recipeRes);
    }

    [ServerRpc(RequireOwnership = false)]
    private void RemoveRecipeServerRpc(ResourceType recipeRes) {
        Dictionary<ResourceType, int> before = new(StationData.RequiredResources);
        StationData.RemoveRecipe(recipeRes);
        SyncRequired(before);
        SetRecipeAmountClientRpc(recipeRes, StationData.RecipesToCraft[recipeRes]);
    }

    [ClientRpc]
    private void SetRecipeAmountClientRpc(ResourceType recipeRes, int amount) {
        StationData.RecipesToCraft[recipeRes] = amount;
    }
}