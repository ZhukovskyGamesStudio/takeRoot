using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Автоматы и краны переключают поселенцы: игрок отдаёт приказ, ближайший свободный идёт к щитку или крану.
// Приказы ведёт хост. Второй игрок просит его и видит, что уже приказано и что переключено
public class HouseSwitchService : IHouseSwitchService {
    private const string OrderKey = "order switch", RefusedKey = "switch order refused";
    private const float RetryDelay = 1f, ClosestSettlerHeadStart = 1f;

    // Дальние места не лучше ближних, а путь ищется к каждому
    private const int MaxPlaces = 6;

    private readonly INetworkService _network;
    private readonly ISettlersService _settlers;
    private readonly IGridService _grid;
    private readonly ISharingService _sharing;
    private readonly List<SwitchOrder> _orders = new();

    // Всё, что хоть раз переключали
    private readonly Dictionary<IHouseToggle, SwitchName> _toggled = new();

    // У второго игрока: что приказано на хосте
    private readonly HashSet<IHouseSwitch> _orderedByHost = new();

    public event Action<Vector2Int> OnOrderRefused;

    public HouseSwitchService(INetworkService network, ISettlersService settlers, IGridService grid, ISharingService sharing) {
        _network = network;
        _settlers = settlers;
        _grid = grid;
        _sharing = sharing;
        sharing.Answer(OrderKey, OnAsked);
        sharing.Listen(RefusedKey, reader => ShowRefusal((Race)reader.ReadByte(), reader.ReadCell()));
        // Отметку ждёт тот, кто только что нажал
        sharing.Share("switch orders", WriteOrders, ReadOrders, 0.1f);
        sharing.ShareEach("switches", () => _toggled.Keys, (w, t) => _toggled[t].Write(w), (w, t) => w.Write(t.IsOn), r => new SwitchName(r).Find() as IHouseToggle, ReadToggle, 0.2f);
    }

    public bool IsOrdered(IHouseSwitch target) => _network.IsHost ? Find(target)?.Switches.Contains(target) == true : _orderedByHost.Contains(target);

    public void Order(IHouseSwitch target) {
        if (_network.IsHost) {
            Order(target, _network.MyRace.Value);
        } else {
            _sharing.Ask(OrderKey, new SwitchName(target).Write);
        }
    }

    private void Order(IHouseSwitch target, Race race) {
        SwitchOrder order = Find(target);
        if (order != null && order.Remove(target)) {
            RemoveIfDone(order);
            return;
        }

        if (order == null) {
            order = CreateOrder(target, race);
            if (order == null) {
                Refuse(race, target.Place);
                return;
            }

            _orders.Add(order);
        }

        order.Add(target);
    }

    public bool TryOrder(IHouseSwitch target, Race race) {
        SwitchOrder order = Find(target);
        if (order == null) {
            order = CreateOrder(target, race);
            if (order == null) {
                return false;
            }

            _orders.Add(order);
        }

        if (!order.Switches.Contains(target)) {
            order.Add(target);
        }

        return true;
    }

    public bool CanReach(IHouseSwitch target, Race race) => CreateOrder(target, race) != null;

    public SwitchOrder TakeOrder(AI.Settler settler) {
        SwitchOrder current = GetOrderOf(settler);
        if (current != null) {
            return current;
        }

        foreach (SwitchOrder order in _orders) {
            if (order.Race != settler.Race || CanGo(order.Assigned) || Time.time < order.NextTryTime ||
                order.Closest != settler && Time.time < order.OpenForAllTime) {
                continue;
            }

            if (settler.Mover.HasPath(order.Destination)) {
                order.Assigned = settler;
                return order;
            }

            order.NextTryTime = Time.time + RetryDelay;
        }

        return null;
    }

    public SwitchOrder GetOrderOf(AI.Settler settler) => _orders.Find(o => o.Assigned == settler);

    public void LeaveOrder(AI.Settler settler) {
        SwitchOrder order = GetOrderOf(settler);
        if (order != null) {
            order.Assigned = null;
            order.NextTryTime = Time.time + RetryDelay;
        }
    }

    public void SwitchNext(SwitchOrder order) {
        IHouseSwitch target = order.Switches[0];
        order.Remove(target);
        target.Switch();
        if (target is IHouseToggle toggle && !_toggled.ContainsKey(toggle)) {
            _toggled[toggle] = new SwitchName(toggle);
        }

        RemoveIfDone(order);
    }

    private void OnAsked(Race race, SharedReader reader) {
        SwitchName name = new(reader);
        IHouseSwitch target = name.Find();
        if (target != null) {
            Order(target, race);
        } else {
            Refuse(race, name.Place);
        }
    }

    private void Refuse(Race race, Vector2Int place) {
        ShowRefusal(race, place);
        _sharing.Tell(RefusedKey, w => {
            w.Write((byte)race);
            w.Write(place);
        });
    }

    // Отказ видит только тот, кто просил
    private void ShowRefusal(Race race, Vector2Int place) {
        if (race == _network.MyRace.Value) {
            OnOrderRefused?.Invoke(place);
        }
    }

    private void WriteOrders(SharedWriter writer) {
        writer.Write((byte)_orders.Sum(o => o.Names.Count));
        foreach (SwitchOrder order in _orders) {
            order.Names.ForEach(n => n.Write(writer));
        }
    }

    private void ReadOrders(SharedReader reader) {
        _orderedByHost.Clear();
        for (int count = reader.ReadByte(); count > 0; count--) {
            if (new SwitchName(reader).Find() is { } target) {
                _orderedByHost.Add(target);
            } else {
                reader.MarkIncomplete();
            }
        }
    }

    private static void ReadToggle(SharedReader reader, IHouseToggle toggle) {
        if (toggle.IsOn != reader.ReadBoolean()) {
            toggle.Switch();
        }
    }

    private SwitchOrder Find(IHouseSwitch target) => _orders.Find(o => o.Place == target.Place);

    private void RemoveIfDone(SwitchOrder order) {
        if (order.Switches.Count == 0) {
            _orders.Remove(order);
        }
    }

    private SwitchOrder CreateOrder(IHouseSwitch target, Race race) {
        List<Vector3> places = target.StandingCells.Select(p => new Vector3(p.x, p.y)).Where(p => _grid.OnMap(p) && !_grid.IsOccupiedPos(p)).Take(MaxPlaces).ToList();
        foreach (AI.Settler settler in _settlers.MySettlers(race).Where(CanGo).OrderBy(s => ((Vector2)s.transform.position - target.Place).sqrMagnitude)) {
            foreach (Vector3 place in places) {
                if (settler.Mover.HasPath(place)) {
                    return new SwitchOrder { Race = race, Place = target.Place, Destination = place, Closest = settler, OpenForAllTime = Time.time + ClosestSettlerHeadStart };
                }
            }
        }

        return null;
    }

    private static bool CanGo(AI.Settler settler) => settler != null && !settler.Data.Dead && !settler.Data.tactical.IsTactical;
}
