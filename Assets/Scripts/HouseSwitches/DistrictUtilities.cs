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

    public DistrictNetworks Networks { get; }
    public NetworkFlow Flow { get; }

    public DistrictUtilities(DistrictNetworks networks) {
        Networks = networks;
        Flow = new NetworkFlow(networks);
        _houseInlets = networks.Nodes.Where(n => n.House != null && n.Type == NetworkNodeType.Inlet).ToLookup(n => (n.House, n.Kind));
        _objects = networks.Nodes.Where(n => n.Object != null).ToLookup(n => n.Object);
        Flow.Changed += Refresh;
    }

    // Дошла ли сеть до дома. Дом без ввода ни от кого не зависит
    public IReadOnlyReactiveProperty<bool> Watch(PlacedHouse house, NetworkKind kind) => Watch((house, kind), _houseInlets[(house, kind)], kind);

    // Горит ли то, что стоит на улице: фонарь, остановка, ларёк
    public IReadOnlyReactiveProperty<bool> Watch(FurniturePlan item) => Watch(item, _objects[item].Where(n => n.Type is NetworkNodeType.Lamp or NetworkNodeType.Inlet), null);

    public NetworkNode GetInlet(PlacedHouse house, NetworkKind kind) => _houseInlets[(house, kind)].FirstOrDefault();

    // Закрытая задвижка на самом вводе тоже отрезает дом
    public bool IsPassing(NetworkNode node, NetworkKind kind) => Flow.IsLive(node, kind) && Flow.IsOpen(node, kind);

    private IReadOnlyReactiveProperty<bool> Watch(object key, IEnumerable<NetworkNode> nodes, NetworkKind? kind) {
        if (!_watched.TryGetValue(key, out WatchedNodes watched)) {
            List<NetworkNode> found = nodes.ToList();
            if (found.Count == 0) {
                return AlwaysLive;
            }

            _watched[key] = watched = new WatchedNodes(found, kind);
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

        public readonly ReactiveProperty<bool> IsLive = new();

        public WatchedNodes(List<NetworkNode> nodes, NetworkKind? kind) {
            _nodes = nodes;
            _kind = kind;
        }

        public void Refresh(DistrictUtilities utilities) {
            IsLive.Value = _nodes.Any(n => utilities.IsPassing(n, _kind ?? n.Kind));
        }
    }
}
