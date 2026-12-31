using System;
using System.Collections.Generic;
using System.Linq;
using LevelGeneration;
using UniRx;

// Коммуникации клетки города: что сейчас живое и что перекрыто. Дома, фонари и линзы следят за ними отсюда
public class DistrictUtilities {
    private readonly ILookup<(PlacedHouse, NetworkKind), NetworkNode> _houseInlets;
    private readonly ILookup<FurniturePlan, NetworkNode> _objects;
    private readonly Dictionary<object, WatchedNodes> _watched = new();
    private readonly HashSet<(PlacedHouse, NetworkKind)> _broken = new();

    // Генераторы и баки поселенцев: питают свой дом, даже когда город остановился
    private readonly Dictionary<(PlacedHouse, NetworkKind), HashSet<object>> _ownSources = new();

    public DistrictNetworks Networks { get; }
    public NetworkFlow Flow { get; }

    // Вентили батарей, которые видно на стене
    public Dictionary<WallItemPlan, Survival.RadiatorValve> RadiatorValves { get; } = new();

    public DistrictUtilities(DistrictNetworks networks) {
        Networks = networks;
        Flow = new NetworkFlow(networks);
        _houseInlets = networks.Nodes.Where(n => n.House != null && n.Type == NetworkNodeType.Inlet).ToLookup(n => (n.House, n.Kind));
        _objects = networks.Nodes.Where(n => n.Object != null).ToLookup(n => n.Object);
        Flow.Changed += Refresh;
    }

    // Дошла ли сеть до дома. Дом без ввода ни от кого не зависит
    public IReadOnlyReactiveProperty<bool> Watch(PlacedHouse house, NetworkKind kind) => Watch((house, kind), _houseInlets[(house, kind)], kind);

    // То же, но выключатель на самом вводе не в счёт: до него сеть всё равно доходит
    public IReadOnlyReactiveProperty<bool> WatchSupply(PlacedHouse house, NetworkKind kind) => Watch((house, kind, true), _houseInlets[(house, kind)], kind, true);

    // Горит ли то, что стоит на улице: фонарь, остановка, ларёк
    public IReadOnlyReactiveProperty<bool> Watch(FurniturePlan item) => Watch(item, _objects[item].Where(n => n.Type is NetworkNodeType.Lamp or NetworkNodeType.Inlet), null);

    // Свой источник подключают внутри дома, поэтому улица от него не питается, а выключатель на вводе ему не мешает
    public void SetOwnSource(PlacedHouse house, NetworkKind kind, object source, bool isOn) {
        if (!_ownSources.TryGetValue((house, kind), out HashSet<object> sources)) {
            _ownSources[(house, kind)] = sources = new HashSet<object>();
        }

        if (isOn ? sources.Add(source) : sources.Remove(source)) {
            Refresh();
        }
    }

    public bool HasOwnSource(PlacedHouse house, NetworkKind kind) => _ownSources.TryGetValue((house, kind), out HashSet<object> sources) && sources.Count > 0;

    public NetworkNode GetInlet(PlacedHouse house, NetworkKind kind) => _houseInlets[(house, kind)].FirstOrDefault();

    // Закрытая задвижка на самом вводе тоже отрезает дом
    public bool IsPassing(NetworkNode node, NetworkKind kind) => Flow.IsLive(node, kind) && Flow.IsOpen(node, kind) && !_broken.Contains((node.House, kind));

    // Внутри дома прорвало: сеть до него доходит, но дому её не достаётся, пока не починят
    public void SetBroken(PlacedHouse house, NetworkKind kind, bool isBroken) {
        if (isBroken ? _broken.Add((house, kind)) : _broken.Remove((house, kind))) {
            Refresh();
        }
    }

    private IReadOnlyReactiveProperty<bool> Watch(object key, IEnumerable<NetworkNode> nodes, NetworkKind? kind, bool isSupply = false) {
        if (!_watched.TryGetValue(key, out WatchedNodes watched)) {
            PlacedHouse house = key is ValueTuple<PlacedHouse, NetworkKind> place ? place.Item1 : null;
            _watched[key] = watched = new WatchedNodes(nodes.ToList(), kind, isSupply, house);
            watched.Refresh(this);
        }

        return watched.IsLive;
    }

    private void Refresh() {
        foreach (WatchedNodes watched in _watched.Values) {
            watched.Refresh(this);
        }
    }

    private class WatchedNodes {
        private readonly List<NetworkNode> _nodes;
        private readonly NetworkKind? _kind;
        private readonly bool _isSupply;

        private readonly PlacedHouse _house;

        public readonly ReactiveProperty<bool> IsLive = new();

        // house — чей свой источник считается, у улицы и у городской подачи null
        public WatchedNodes(List<NetworkNode> nodes, NetworkKind? kind, bool isSupply, PlacedHouse house) {
            _house = house;
            _nodes = nodes;
            _kind = kind;
            _isSupply = isSupply;
        }

        public void Refresh(DistrictUtilities utilities) {
            IsLive.Value = _house != null && utilities.HasOwnSource(_house, _kind.Value) || IsFedByCity(utilities);
        }

        // Без ввода дом зависит только от самого города
        private bool IsFedByCity(DistrictUtilities utilities) {
            return _nodes.Count == 0 ? utilities.Flow.IsSupplied(_kind ?? NetworkKind.LowVoltage) : _nodes.Any(n => _isSupply ? utilities.Flow.IsLive(n, _kind ?? n.Kind) : utilities.IsPassing(n, _kind ?? n.Kind));
        }
    }
}
