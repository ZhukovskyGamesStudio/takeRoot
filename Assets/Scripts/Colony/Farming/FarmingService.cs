using System;
using System.Collections.Generic;
using CodeBase.Services;
using Survival;
using UnityEngine;
using UnityEngine.InputSystem.LowLevel;

public class FarmingService : IFarmingService, IUpdatable, IDisposable {
    private IUpdateService _updateService;
    private readonly IInputService _inputService;
    private readonly INetworkService _networkService;

    // Игровые часы между расчётами: растение меняется медленно, а грядок бывает много
    private const float StepHours = 0.05f, MaxStepHours = 1f, NoticeHours = 6f;

    private GameClock _clock;
    private float _hours, _nextNoticeHour;
    private List<FarmingPlantConfig> _farmingPlantConfigs;
    public List<FarmingPlantConfig> AvailableFarmingPlantConfigs => _farmingPlantConfigs;
    public IReadOnlyList<FarmingPlot> FarmingPlots => ActiveObjects<FarmingPlot>.All;

    private bool _isCutting;
    private FarmingPlantConfig _selectedPlantToPlant;

    public FarmingService(IUpdateService updateService, IConfigsProvider configsProvider, IInputService inputService, INetworkService networkService) {
        _updateService = updateService;
        _inputService = inputService;
        _networkService = networkService;

        _farmingPlantConfigs = configsProvider.GetAll<FarmingPlantConfig>();
        inputService.OnSelectionEnd += OnSelectionEnd;

        _updateService.Register(this);
    }

    private void OnSelectionEnd(Rect selectedArea) {
        if (_selectedPlantToPlant) {
            foreach (var plot in FarmingPlots) {
                if (selectedArea.Contains(plot.transform.position) && plot.PlantType == FarmingPlantType.None) {
                    plot.ChangePlantServerRpc(_selectedPlantToPlant.PlantType);
                }
            }
        }

        if (_isCutting) {
            foreach (var plot in FarmingPlots) {
                if (selectedArea.Contains(plot.transform.position) && plot.PlantType != FarmingPlantType.None) {
                    plot.CutPlantServerRpc();
                }
            }
        }
    }

    public void Update() {
        if (_isCutting) {
            if (_inputService.GetKeyDown(KeyCode.Escape) || _inputService.GetMouseButtonDown(MouseButton.Right)) {
                _isCutting = false;
            }
        }

        if (_networkService.IsHost) {
            UpdateFarmingPlots();
        }
    }

    // По игровым часам: перемотка времени растит так же, как обычный ход
    private void UpdateFarmingPlots() {
        if (_clock == null) {
            _clock = ServiceLocator.Container.Single<GameClock>();
            _hours = _clock.Hours;
        }

        float passed = _clock.Hours - _hours;
        if (passed >= 0f && passed < StepHours) {
            return;
        }

        _hours = _clock.Hours;
        passed = Mathf.Clamp(passed, 0f, MaxStepHours);
        foreach (FarmingPlot plot in FarmingPlots) {
            if (plot.Live(passed)) {
                Report(plot);
            }
        }
    }

    // Грядки гибнут рядами: одной строки на всех хватит
    private void Report(FarmingPlot plot) {
        if (_clock.Hours < _nextNoticeHour) {
            return;
        }

        _nextNoticeHour = _clock.Hours + NoticeHours;
        ServiceLocator.Container.Single<INotificationsService>().Show(NotificationType.Alarm, "Урожай на грядке погиб", plot.transform.position);
    }

    public void SelectPlantToPlant(FarmingPlantConfig config) {
        _selectedPlantToPlant = config;
        _isCutting = false;
    }

    public void SelectCut() {
        _isCutting = true;
        _selectedPlantToPlant = null;
    }

    public void DeselectAll() {
        _isCutting = false;
        _selectedPlantToPlant = null;
    }

    public void Dispose() {
        _updateService.Unregister(this);
    }
}