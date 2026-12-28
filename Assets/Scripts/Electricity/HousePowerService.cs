using System;
using System.Collections.Generic;
using System.Linq;
using LevelGeneration;
using UnityEngine;

// Автоматы переключают поселенцы: игрок отдаёт приказ, ближайший свободный идёт к щитку.
// Дома со щитками есть только в сгенерированном городе, а он пока открыт в одиночной игре, поэтому по сети ничего не передаётся
public class HousePowerService : IHousePowerService {
    private const float RetryDelay = 1f, ClosestSettlerHeadStart = 1f;

    // Перед щитком может стоять мебель
    private static readonly Vector2Int[] Places = { new(0, -1), new(-1, -1), new(1, -1), new(0, -2), new(-1, -2), new(1, -2) };

    private readonly INetworkService _network;
    private readonly ISettlersService _settlers;
    private readonly IGridService _grid;
    private readonly List<PanelOrder> _orders = new();

    public event Action<Vector2Int> OnOrderRefused;

    public HousePowerService(INetworkService network, ISettlersService settlers, IGridService grid) {
        _network = network;
        _settlers = settlers;
        _grid = grid;
    }

    public bool IsOrdered(HousePower house, Circuits breaker) => Find(house)?.Breakers.Contains(breaker) == true;

    public void Order(HousePower house, Circuits breaker) {
        PanelOrder order = Find(house);
        if (order != null && order.Breakers.Remove(breaker)) {
            RemoveIfDone(order);
            return;
        }

        if (order == null) {
            order = CreateOrder(house, _network.MyRace.Value);
            if (order == null) {
                OnOrderRefused?.Invoke(house.Panel);
                return;
            }

            _orders.Add(order);
        }

        order.Breakers.Add(breaker);
    }

    public PanelOrder TakeOrder(AI.Settler settler) {
        PanelOrder current = GetOrderOf(settler);
        if (current != null) {
            return current;
        }

        foreach (PanelOrder order in _orders) {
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

    public PanelOrder GetOrderOf(AI.Settler settler) => _orders.Find(o => o.Assigned == settler);

    public void LeaveOrder(AI.Settler settler) {
        PanelOrder order = GetOrderOf(settler);
        if (order != null) {
            order.Assigned = null;
            order.NextTryTime = Time.time + RetryDelay;
        }
    }

    public void SwitchNext(PanelOrder order) {
        Circuits breaker = order.Breakers[0];
        order.Breakers.RemoveAt(0);
        order.House.Switch(breaker);
        RemoveIfDone(order);
    }

    private PanelOrder Find(HousePower house) => _orders.Find(o => o.House == house);

    private void RemoveIfDone(PanelOrder order) {
        if (order.Breakers.Count == 0) {
            _orders.Remove(order);
        }
    }

    private PanelOrder CreateOrder(HousePower house, Race race) {
        List<Vector3> places = Places.Select(p => house.Panel + p).Select(p => new Vector3(p.x, p.y)).Where(p => _grid.OnMap(p) && !_grid.IsOccupiedPos(p)).ToList();
        foreach (AI.Settler settler in _settlers.MySettlers(race).Where(CanGo).OrderBy(s => ((Vector2)s.transform.position - house.Panel).sqrMagnitude)) {
            foreach (Vector3 place in places) {
                if (settler.Mover.HasPath(place)) {
                    return new PanelOrder { Race = race, House = house, Destination = place, Closest = settler, OpenForAllTime = Time.time + ClosestSettlerHeadStart };
                }
            }
        }

        return null;
    }

    private static bool CanGo(AI.Settler settler) => settler != null && !settler.Data.Dead && !settler.Data.tactical.IsTactical;
}
