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

    // С мелкой нуждой поселенец обычно справляется сам: строка появляется, если за это время не справился.
    // И держится чуть дольше самой беды, чтобы не мигать
    private const float PATIENCE = 20f, NEEDS_PATIENCE = 30f, LINGER = 20f, NEEDS_LINGER = 45f;

    // Зомби бродит у дома туда-сюда, а грусть приходит и уходит вместе с погодой
    private const float RESTLESS_LINGER = 90f, MOOD_PATIENCE = 60f;

    // Беда, которая только что прошла, возвращается в список не сразу: иначе одна и та же строка приходит по пять раз на дню
    private const float REPEAT_TIME = 360f, REPEAT_PATIENCE = 120f;

    private readonly IUpdateService _updateService;
    private readonly INotificationsService _notifications;
    private readonly INetworkService _network;
    private readonly ISettlersService _settlers;
    private readonly IStorageService _storages;
    private readonly IResourceManager _resources;
    private readonly IBuildingService _building;
    private readonly IResearchService _researches;

    private readonly List<Warning> _warnings;
    private readonly List<Func<List<AI.Settler>, WarningData>> _needs;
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

        _needs = new List<Func<List<AI.Settler>, WarningData>> { GetHungry, GetTired, GetUncared };
        _warnings = new List<Warning> {
            new(NotificationType.Alarm, GetZombies) { Linger = RESTLESS_LINGER },
            new(NotificationType.Alarm, GetNeeds, NEEDS_PATIENCE) { Linger = NEEDS_LINGER },
            new(NotificationType.Warning, GetNoFoodSource, PATIENCE),
            new(NotificationType.Warning, GetNoBeds, PATIENCE),
            new(NotificationType.Warning, GetStorageProblem, PATIENCE),
            new(NotificationType.Warning, GetMissingMaterials, PATIENCE),
            new(NotificationType.Warning, GetNoResearch, PATIENCE)
        };
        _nextCheckTime = Time.unscaledTime + START_DELAY;
        _raceSubscription = _network.MyRace.Skip(1).Subscribe(_ => SwitchRace());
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

    public void Add(NotificationType type, Func<List<AI.Settler>, WarningData> get) {
        _warnings.Add(new Warning(type, get, type == NotificationType.Alarm ? 0f : MOOD_PATIENCE) { Linger = RESTLESS_LINGER });
    }

    public void AddNeed(Func<List<AI.Settler>, WarningData> get) {
        _needs.Add(get);
    }

    // Чужие строки убираем сразу, а то, о чём этой расе уже говорили, возвращаем без ожидания
    private void SwitchRace() {
        _nextCheckTime = 0;
        foreach (Warning warning in _warnings) {
            if (warning.Shown != null) {
                _notifications.NotificationRemoved?.Invoke(warning.Shown);
            }

            (warning.Shown, warning.Other) = (warning.Other, warning.Shown);
            (warning.HideTime, warning.OtherHideTime) = (warning.OtherHideTime, warning.HideTime);
            // Пока ею не играли, беда могла пройти: такую строку уберёт первая же проверка
            warning.ChangeTime = warning.Shown != null ? float.NegativeInfinity : Time.time;
            if (warning.Shown != null) {
                _notifications.NewNotification?.Invoke(warning.Shown);
            }
        }
    }

    private void Refresh(Warning warning, List<AI.Settler> mySettlers) {
        WarningData data = warning.Get(mySettlers);
        bool isShown = warning.Shown != null;
        if (data != null == isShown) {
            warning.ChangeTime = Time.time;
        } else if (Time.time - warning.ChangeTime < (isShown ? warning.Linger : warning.GetPatience())) {
            return;
        }

        if (data == null) {
            if (warning.Shown != null) {
                _notifications.NotificationRemoved?.Invoke(warning.Shown);
                warning.Shown = null;
                warning.HideTime = Time.time;
            }

            return;
        }

        if (warning.Shown == null) {
            warning.Shown = new NotificationData { Type = warning.Type, Message = data.Message, Hint = data.Hint, Position = data.Position, IsDeletable = false };
            _notifications.NewNotification?.Invoke(warning.Shown);
            return;
        }

        warning.Shown.Position = data.Position;
        if (warning.Shown.Message != data.Message || warning.Shown.Hint != data.Hint) {
            warning.Shown.Message = data.Message;
            warning.Shown.Hint = data.Hint;
            _notifications.NotificationChanged?.Invoke(warning.Shown);
        }
    }

    private WarningData GetZombies(List<AI.Settler> settlers) {
        List<AI.Zombie> near = FindAll<AI.Zombie>().Where(z => settlers.Any(s => Vector3.Distance(s.transform.position, z.transform.position) < ZOMBIE_ALERT_DISTANCE)).ToList();
        return near.Count == 0 ? null : new WarningData { Message = Localization.Get("Зомби рядом: {0}", near.Count), Hint = "Уведите своих внутрь или обойдите", Position = near[0].transform.position };
    }

    private WarningData GetNeeds(List<AI.Settler> settlers) {
        List<WarningData> troubles = _needs.Select(get => get(settlers)).Where(d => d != null).ToList();
        return troubles.Count == 0 ? null : new WarningData {
            Message = string.Join(". ", troubles.Select(t => t.Message)), Hint = string.Join("\n", troubles.Select(t => Localization.Get(t.Hint))), Position = troubles[0].Position
        };
    }

    private WarningData GetHungry(List<AI.Settler> settlers) {
        return WarningData.Of(IsPlants ? "Хотят пить" : "Разряжаются", settlers, s => s.Data.needs.Value.SatietyData.LowSatiety, IsPlants ? "Наполните кулер или пустите воду по трубам" : "Нужна розетка с током или зарядное место");
    }

    private WarningData GetTired(List<AI.Settler> settlers) {
        return WarningData.Of("Валятся с ног", settlers, s => s.Data.needs.Value.Energy.IsCriticalTired, "Каждому нужно своё место отдыха");
    }

    private WarningData GetUncared(List<AI.Settler> settlers) {
        return WarningData.Of("Нужен уход", settlers, s => s.Data.needs.Value.CareData.LowCare, "За ними ухаживают другие поселенцы: поднимите приоритет ухода");
    }

    private WarningData GetNoFoodSource(List<AI.Settler> settlers) {
        if (IsPlants) {
            List<Cooler> coolers = FindAll<Cooler>().ToList();
            if (coolers.Any(c => c.HasWater)) {
                return null;
            }

            return coolers.Count == 0
                ? new WarningData { Message = Localization.Get("Нет воды: постройте кулер"), Hint = "Кулер строится в разделе «Постройки», вкладка «быт». Растения сами его наполнят" }
                : new WarningData { Message = Localization.Get("Нет воды: кулер пуст"), Hint = "Растения наполнят его сами, если им хватает времени: проверьте приоритеты", Position = coolers[0].transform.position };
        }

        List<IChargingPlace> places = ActiveObjects<IChargingPlace>.All.Where(p => p.IsKnownTo(Race.Robots)).ToList();
        if (places.Any(p => p.IsWorthGoing)) {
            return null;
        }

        return places.Any(p => p is HouseSocket)
            ? new WarningData { Message = Localization.Get("Негде зарядиться роботам: в розетках нет тока"), Hint = "Проверьте автоматы в щите или подключите свой генератор" }
            : new WarningData { Message = Localization.Get("Негде зарядиться: найдите розетку"), Hint = "Отметьте тёмную комнату кнопкой «исследовать» (E): там могут быть розетки" };
    }

    private WarningData GetNoBeds(List<AI.Settler> settlers) {
        return FindAll<Bed>().Any(b => b.Race == _network.MyRace.Value) ? null : new WarningData { Message = Localization.Get(IsPlants ? "Негде спать: постройте горшок для растений" : "Негде спать: постройте подставку для техники"), Hint = "Это их кровать, она во вкладке «быт»" };
    }

    private WarningData GetStorageProblem(List<AI.Settler> settlers) {
        if (_storages.Storages.Count == 0) {
            return new WarningData { Message = Localization.Get("Нет склада: постройте ящик"), Hint = "Без склада добытое лежит на полу" };
        }

        bool hasNoSpace = FindAll<Resource>().Any(r => _storages.Storages.All(s => s.GetFreeSpace(r.Type) == 0));
        return hasNoSpace ? new WarningData { Message = Localization.Get("На складе нет места"), Hint = "Постройте ещё один ящик" } : null;
    }

    // Что уже принесли к чертежу, знает только хост
    private WarningData GetMissingMaterials(List<AI.Settler> settlers) {
        if (!_network.IsHost) {
            return null;
        }

        Dictionary<ResourceType, int> available = _resources.TotalResources();
        List<string> names = _building.Blueprints
            .Where(b => b.IsPlaced && b.GetMissingResources().Any(type => !available.ContainsKey(type)))
            .Select(b => b.Name)
            .Distinct()
            .ToList();
        return names.Count == 0 ? null : new WarningData {
            Message = Localization.Get("Не хватает материалов: {0}", string.Join(", ", names.Select(Localization.Get))), Hint = "Обыщите или разберите мебель, либо снесите чертёж"
        };
    }

    private WarningData GetNoResearch(List<AI.Settler> settlers) {
        if (_researches.GetResearchData().CurrentResearch != Research.None || FindAll<ResearchStation>().Count == 0) {
            return null;
        }

        bool canResearch = _researches.GetInitResearchData().Values.Any(r => r.Researchable && !r.IsDisabled && !_researches.IsResearched(r.Id));
        return canResearch ? new WarningData { Message = Localization.Get("Не выбрано исследование"), Hint = "Откройте «Технологии» и выберите, что изучать" } : null;
    }

    private bool IsPlants => _network.MyRace.Value == Race.Plants;

    private static IReadOnlyList<T> FindAll<T>() where T : Object {
        return ActiveObjects<T>.All;
    }

    public void Dispose() {
        _raceSubscription.Dispose();
        _updateService.Unregister(this);
    }

    private class Warning {
        public readonly NotificationType Type;
        public readonly Func<List<AI.Settler>, WarningData> Get;
        public readonly float Patience;
        public NotificationData Shown;

        // Та же строка у второй расы, пока игрок управляет первой
        public NotificationData Other;
        public float OtherHideTime = float.NegativeInfinity;

        // Когда показанное в последний раз совпадало с делом
        public float ChangeTime, HideTime = float.NegativeInfinity;
        public float Linger = LINGER;

        public Warning(NotificationType type, Func<List<AI.Settler>, WarningData> get, float patience = 0f) {
            Type = type;
            Get = get;
            Patience = patience;
        }

        // Опасность рядом не ждёт никогда
        public float GetPatience() => Patience > 0f && Time.time - HideTime < REPEAT_TIME ? REPEAT_PATIENCE : Patience;
    }
}
