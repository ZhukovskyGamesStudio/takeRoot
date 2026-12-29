using System;
using System.Collections.Generic;
using System.Linq;
using GameResources;
using UniRx;
using UnityEngine;
using Object = UnityEngine.Object;

// Предупреждения, которые нельзя скрыть: висят, пока не устранена причина
public class WarningsService : IWarningsService, IUpdatable {
    private const float CHECK_INTERVAL = 1f;
    private const float START_DELAY = 3f;
    private const float ZOMBIE_ALERT_DISTANCE = 10f;

    private readonly IUpdateService _updateService;
    private readonly INotificationsService _notifications;
    private readonly INetworkService _network;
    private readonly ISettlersService _settlers;
    private readonly IStorageService _storages;
    private readonly IResourceManager _resources;
    private readonly IBuildingService _building;
    private readonly IResearchService _researches;

    private readonly List<Warning> _warnings;
    private float _nextCheckTime;
    private readonly IDisposable _raceSubscription;

    public WarningsService(IUpdateService updateService, INotificationsService notifications, INetworkService network, ISettlersService settlers,
        IStorageService storages, IResourceManager resources, IBuildingService building, IResearchService researches) {
        _updateService = updateService;
        _notifications = notifications;
        _network = network;
        _settlers = settlers;
        _storages = storages;
        _resources = resources;
        _building = building;
        _researches = researches;

        _warnings = new List<Warning> {
            new(NotificationType.Alarm, GetZombies),
            new(NotificationType.Alarm, GetHungry),
            new(NotificationType.Alarm, GetTired),
            new(NotificationType.Alarm, GetUncared),
            new(NotificationType.Warning, GetNoFoodSource),
            new(NotificationType.Warning, GetNoBeds),
            new(NotificationType.Warning, GetStorageProblem),
            new(NotificationType.Warning, GetMissingMaterials),
            new(NotificationType.Warning, GetNoResearch)
        };
        _nextCheckTime = Time.unscaledTime + START_DELAY;
        _raceSubscription = _network.MyRace.Skip(1).Subscribe(_ => _nextCheckTime = 0);
        _updateService.Register(this);
    }

    public void Update() {
        if (Time.unscaledTime < _nextCheckTime) {
            return;
        }

        _nextCheckTime = Time.unscaledTime + CHECK_INTERVAL;
        List<AI.Settler> mySettlers = _settlers.MySettlers(_network.MyRace.Value);
        foreach (Warning warning in _warnings) {
            Refresh(warning, mySettlers);
        }
    }

    private void Refresh(Warning warning, List<AI.Settler> mySettlers) {
        string message = warning.GetMessage(mySettlers);
        if (message == null) {
            if (warning.Shown != null) {
                _notifications.NotificationRemoved?.Invoke(warning.Shown);
                warning.Shown = null;
            }

            return;
        }

        if (warning.Shown == null) {
            warning.Shown = new NotificationData { Type = warning.Type, Message = message, IsDeletable = false };
            _notifications.NewNotification?.Invoke(warning.Shown);
        } else if (warning.Shown.Message != message) {
            warning.Shown.Message = message;
            _notifications.NotificationChanged?.Invoke(warning.Shown);
        }
    }

    private string GetZombies(List<AI.Settler> settlers) {
        int count = FindAll<AI.Zombie>().Count(z => settlers.Any(s => Vector3.Distance(s.transform.position, z.transform.position) < ZOMBIE_ALERT_DISTANCE));
        return count > 0 ? Localization.Get("Зомби рядом: {0}", count) : null;
    }

    private string GetHungry(List<AI.Settler> settlers) {
        return GetNames(IsPlants ? "Хотят пить" : "Разряжаются", settlers, s => s.Data.needs.Value.SatietyData.LowSatiety);
    }

    private string GetTired(List<AI.Settler> settlers) {
        return GetNames("Валятся с ног", settlers, s => s.Data.needs.Value.Energy.IsCriticalTired);
    }

    private string GetUncared(List<AI.Settler> settlers) {
        return GetNames("Нужен уход", settlers, s => s.Data.needs.Value.CareData.LowCare);
    }

    private string GetNoFoodSource(List<AI.Settler> settlers) {
        if (IsPlants) {
            return FindAll<Cooler>().Any(c => c.HasWater) ? null : Localization.Get("Нет воды: нужен полный кулер");
        }

        List<IChargingPlace> places = ActiveObjects<IChargingPlace>.All.Where(p => p.IsKnownTo(Race.Robots)).ToList();
        if (places.Any(p => p.IsWorthGoing)) {
            return null;
        }

        return Localization.Get(places.Any(p => p is HouseSocket) ? "Негде зарядиться роботам: в розетках нет тока" : "Негде зарядиться роботам");
    }

    private string GetNoBeds(List<AI.Settler> settlers) {
        return FindAll<Bed>().Any(b => b.Race == _network.MyRace.Value) ? null : Localization.Get("Негде спать: нет места отдыха");
    }

    private string GetStorageProblem(List<AI.Settler> settlers) {
        if (_storages.Storages.Count == 0) {
            return Localization.Get("Нет склада: постройте ящик");
        }

        bool hasNoSpace = FindAll<Resource>().Any(r => _storages.Storages.All(s => s.GetFreeSpace(r.Type) == 0));
        return hasNoSpace ? Localization.Get("На складе нет места") : null;
    }

    // Что уже принесли к чертежу, знает только хост
    private string GetMissingMaterials(List<AI.Settler> settlers) {
        if (!_network.IsHost) {
            return null;
        }

        Dictionary<ResourceType, int> available = _resources.TotalResources();
        List<string> names = _building.Blueprints
            .Where(b => b.IsPlaced && b.GetMissingResources().Any(type => !available.ContainsKey(type)))
            .Select(b => b.Name)
            .Distinct()
            .ToList();
        return names.Count > 0 ? Localization.Get("Не хватает материалов: {0}", string.Join(", ", names.Select(Localization.Get))) : null;
    }

    private string GetNoResearch(List<AI.Settler> settlers) {
        if (_researches.GetResearchData().CurrentResearch != Research.None || FindAll<ResearchStation>().Count == 0) {
            return null;
        }

        bool canResearch = _researches.GetInitResearchData().Values.Any(r => r.Researchable && !r.IsDisabled && !_researches.IsResearched(r.Id));
        return canResearch ? Localization.Get("Не выбрано исследование") : null;
    }

    private bool IsPlants => _network.MyRace.Value == Race.Plants;

    private static string GetNames(string title, List<AI.Settler> settlers, Func<AI.Settler, bool> hasProblem) {
        List<string> names = settlers.Where(s => !s.Data.Dead && hasProblem(s)).Select(s => s.Data.names.Name).ToList();
        return names.Count > 0 ? $"{Localization.Get(title)}: {string.Join(", ", names.Select(Localization.Get))}" : null;
    }

    private static IReadOnlyList<T> FindAll<T>() where T : Object {
        return ActiveObjects<T>.All;
    }

    public void Dispose() {
        _raceSubscription.Dispose();
        _updateService.Unregister(this);
    }

    private class Warning {
        public readonly NotificationType Type;
        public readonly Func<List<AI.Settler>, string> GetMessage;
        public NotificationData Shown;

        public Warning(NotificationType type, Func<List<AI.Settler>, string> getMessage) {
            Type = type;
            GetMessage = getMessage;
        }
    }
}
