using System.Collections.Generic;
using System.Linq;
using LevelGeneration;
using UniRx;

// Коммуникации клетки города: что сейчас живое и что перекрыто. Дома, фонари и линзы следят за ними отсюда
public class DistrictUtilities {
    private static readonly IReadOnlyReactiveProperty<bool> AlwaysLive = new ReactiveProperty<bool>(true);

    private readonly ILookup<(PlacedHouse, NetworkKind), NetworkNode> _houseInlets;
    private readonly ILookup<FurniturePlan, NetworkNode> _objects;
    private readonly Dictionary<object, WatchedNodes> _watched = new();
    private readonly HashSet<(PlacedHouse, NetworkKind)> _broken = new();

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
            List<NetworkNode> found = nodes.ToList();
            if (found.Count == 0) {
                return AlwaysLive;
            }

            _watched[key] = watched = new WatchedNodes(found, kind, isSupply);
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

        public readonly ReactiveProperty<bool> IsLive = new();

        public WatchedNodes(List<NetworkNode> nodes, NetworkKind? kind, bool isSupply) {
            _nodes = nodes;
            _kind = kind;
            _isSupply = isSupply;
        }

        public void Refresh(DistrictUtilities utilities) {
            IsLive.Value = _nodes.Any(n => _isSupply ? utilities.Flow.IsLive(n, _kind ?? n.Kind) : utilities.IsPassing(n, _kind ?? n.Kind));
        }
    }
}
