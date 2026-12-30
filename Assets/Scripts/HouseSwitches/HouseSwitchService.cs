using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Автоматы и краны переключают поселенцы: игрок отдаёт приказ, ближайший свободный идёт к щитку или крану.
// Дома с током и водой есть только в сгенерированном городе, а он пока открыт в одиночной игре, поэтому по сети ничего не передаётся
public class HouseSwitchService : IHouseSwitchService {
    private const float RetryDelay = 1f, ClosestSettlerHeadStart = 1f;

    // Дальние места не лучше ближних, а путь ищется к каждому
    private const int MaxPlaces = 6;

    private readonly INetworkService _network;
    private readonly ISettlersService _settlers;
    private readonly IGridService _grid;
    private readonly List<SwitchOrder> _orders = new();

    public event Action<Vector2Int> OnOrderRefused;

    public HouseSwitchService(INetworkService network, ISettlersService settlers, IGridService grid) {
        _network = network;
        _settlers = settlers;
        _grid = grid;
    }

    public bool IsOrdered(IHouseSwitch target) => Find(target)?.Switches.Contains(target) == true;

    public void Order(IHouseSwitch target) {
        SwitchOrder order = Find(target);
        if (order != null && order.Switches.Remove(target)) {
            RemoveIfDone(order);
            return;
        }

        if (order == null) {
            order = CreateOrder(target, _network.MyRace.Value);
            if (order == null) {
                OnOrderRefused?.Invoke(target.Place);
                return;
            }

            _orders.Add(order);
        }

        order.Switches.Add(target);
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
            order.Switches.Add(target);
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
        order.Switches.RemoveAt(0);
        target.Switch();
        RemoveIfDone(order);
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
