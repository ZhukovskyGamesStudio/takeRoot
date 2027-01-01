using System;
using System.Collections.Generic;
using System.Linq;
using CodeBase.Services;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

public class BuildingsPanelView : NetworkBehaviour {
    [SerializeField]
    private BuildingPanelGridView _itemPrefab;

    [SerializeField]
    private Transform _gridItemsContainer;

    [SerializeField]
    private TextMeshProUGUI _categoryHeader;
    [SerializeField]
    private int _shownAmount = 9;

    [SerializeField]
    private ToggleGroup _toggleGroup;

    [SerializeField]
    private BuildingsPanelInfoPage _infoPage;

    [SerializeField]
    private AYellowpaper.SerializedCollections.SerializedDictionary<BuildingCategory, Toggle> _categoryToggles;

    [SerializeField]
    private AYellowpaper.SerializedCollections.SerializedDictionary<BuildingCategory, string> _categoryNames;
    
    [Header("Remove from here!!!"), SerializeField]
    private List<BuildingRecipeConfig> _mockRecipeConfigs;

    private List<BuildingPanelGridView> _gridItems;
    private List<BuildingRecipeConfig> _recipeConfigs;
    private BuildingRecipeConfig _selectedConfig;
    private Action<string, Race> _onBuild;

    [SerializeField]
    private AYellowpaper.SerializedCollections.SerializedDictionary<BuildingCategory, GameObject> _categoryBadges;

    // Открытые исследованием постройки, на которые игрок ещё не нажимал
    private readonly HashSet<BuildingRecipeConfig> _newBuildings = new();
    private HashSet<BuildingRecipeConfig> _unlockedBuildings;

    private BuildingCategory _currentCategory = BuildingCategory.General;
    private IResearchService _researchService;

    public Action<Research> OnShowResearch { get; set; }
    public event Action<bool> OnNewBuildingsChanged;

    private void InitToggles() {
        foreach (KeyValuePair<BuildingCategory, Toggle> kvp in _categoryToggles) {
            kvp.Value.gameObject.AddComponent<Survival.HintTarget>().Set(_categoryNames[kvp.Key]);
            kvp.Value.onValueChanged.AddListener(isOn => {
                if (isOn) {
                    _currentCategory = kvp.Key;
                    UpdateCategory();
                    _infoPage.SetEmptyData();
                }
            });
        }
    }

    private void OnEnable() {
        _infoPage.SetEmptyData();
        ScrollToFirst();
    }

    protected override void OnNetworkPostSpawn() {
        base.OnNetworkPostSpawn();
        InitToggles();
        gameObject.SetActive(false);
    }

    private void CreateEmptyGrid() {
        _gridItems = new List<BuildingPanelGridView>();
        AddGridItems(_shownAmount);
    }

    private void AddGridItems(int amount) {
        while (_gridItems.Count < amount) {
            BuildingPanelGridView item = Instantiate(_itemPrefab, _gridItemsContainer);
            item.Init(OpenInfoPanel, _toggleGroup);
            _gridItems.Add(item);
        }
    }

    public void SetData(List<BuildingRecipeConfig> costConfigs, Action<string, Race> onBuild) {
        _onBuild = onBuild;
        if (_gridItems == null) {
            CreateEmptyGrid();
        }

        _researchService = ServiceLocator.Container.Single<IResearchService>();
        _researchService.OnResearchFinished += OnResearchFinished;
        _recipeConfigs = costConfigs;
        _unlockedBuildings = GetUnlockedBuildings();
        UpdateCategory();
        UpdateBadges();
    }

    private HashSet<BuildingRecipeConfig> GetUnlockedBuildings() {
        return _recipeConfigs.Where(c => IsAvailable(c) && !IsLocked(c)).ToHashSet();
    }

    private static bool IsAvailable(BuildingRecipeConfig config) {
        return config.IsHumanBuilding == DevFlags.IsHumanBuildingsBuildable;
    }

    private void UpdateBadges() {
        foreach ((BuildingCategory category, GameObject badge) in _categoryBadges) {
            badge.SetActive(_newBuildings.Any(c => c.BuildingCategory == category));
        }

        OnNewBuildingsChanged?.Invoke(_newBuildings.Count > 0);
    }

    private void OnResearchFinished() {
        HashSet<BuildingRecipeConfig> unlocked = GetUnlockedBuildings();
        _newBuildings.UnionWith(unlocked.Except(_unlockedBuildings));
        _unlockedBuildings.UnionWith(unlocked);
        UpdateBadges();
        UpdateCategory();
        _infoPage.SetEmptyData();
    }

    private void UpdateCategory() {
        foreach (BuildingPanelGridView item in _gridItems) {
            item.gameObject.SetActive(false);
        }

        List<BuildingRecipeConfig> curShown = _recipeConfigs
            .Where(c => c.BuildingCategory == _currentCategory && IsAvailable(c))
            .Where(c => !IsLocked(c) || CanBeResearched(c.RequiredResearch))
            .OrderBy(IsLocked)
            // Простое, без исследований, — первым: с него начинают
            .ThenBy(c => c.RequiredResearch != Research.None)
            .ToList();

        AddGridItems(curShown.Count);
        for (int i = 0; i < curShown.Count; i++) {
            _gridItems[i].gameObject.SetActive(true);
            _gridItems[i].SetData(curShown[i], IsLocked(curShown[i]), _newBuildings.Contains(curShown[i]));
        }

        _categoryHeader.SetLocalized(_categoryNames[_currentCategory]);
        ScrollToFirst();
    }

    // Сетка растёт снизу вверх: первые постройки лежат внизу
    private void ScrollToFirst() {
        ScrollRect scroll = _gridItemsContainer.GetComponentInParent<ScrollRect>(true);
        if (scroll != null && isActiveAndEnabled) {
            Canvas.ForceUpdateCanvases();
            scroll.verticalNormalizedPosition = 0f;
        }
    }

    private void OpenInfoPanel(BuildingRecipeConfig config) {
        _selectedConfig = config;
        if (_newBuildings.Remove(config)) {
            UpdateBadges();
        }

        if (IsLocked(config)) {
            _infoPage.SetLockedData(config, _researchService.GetInitResearchData()[config.RequiredResearch].DisplayName);
        } else {
            _infoPage.SetData(config, ServiceLocator.Container.Single<IResourceManager>().TotalResources());
        }
    }

    private bool IsLocked(BuildingRecipeConfig config) {
        return config.RequiredResearch != Research.None && !_researchService.IsResearched(config.RequiredResearch);
    }

    private bool CanBeResearched(Research research) {
        ResearchData data = _researchService.GetInitResearchData()[research];
        return data.Researchable && !data.IsDisabled;
    }

    public void ShowResearch() {
        OnShowResearch?.Invoke(_selectedConfig.RequiredResearch);
    }

    public void Build() {
        BuildServerRpc(_selectedConfig.name, ServiceLocator.Container.Single<INetworkService>().MyRace.Value);
    }

    [ServerRpc(RequireOwnership = false)]
    private void BuildServerRpc(string buildingName, Race race) {
        _onBuild?.Invoke(buildingName, race);
    }
}