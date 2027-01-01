using System;
using System.Collections.Generic;
using System.Linq;
using UniRx;
using UnityEngine;
using Object = UnityEngine.Object;

public class ExplorationService : IExplorationService, IDisposable {
    private const int DestinationRadius = 3;
    private const int MaxDestinationsToCheck = 8;
    private const float ClosestSettlerHeadStart = 1f;
    private const float RetryDelay = 1f;
    private const float HintAlpha = 0.5f;

    private readonly INetworkService _network;
    private readonly ISettlersService _settlers;
    private readonly IGridService _grid;
    private readonly SpriteRenderer _markPrefab;
    private readonly IDisposable _raceSubscription;

    private readonly List<ExploreOrder> _orders = new();
    private readonly Dictionary<(Race race, Vector2Int cell), SpriteRenderer> _marks = new();
    private SpriteRenderer _hint;

    public Action<Vector2Int> OnOrderRefused { get; set; }

    public ExplorationService(INetworkService network, ISettlersService settlers, IGridService grid, IConfigsProvider configs, ISharingService sharing) {
        _network = network;
        _settlers = settlers;
        _grid = grid;
        _markPrefab = configs.Get<FogOfWarConfig>().ExploreMarkPrefab;
        _raceSubscription = _network.MyRace.Subscribe(_ => UpdateMarksVisibility());
        sharing.CatchUp("explore marks", WriteMarks, ReadMarks);
    }

    private void WriteMarks(SharedWriter writer) {
        writer.Write(_marks.Count);
        foreach ((Race race, Vector2Int cell) in _marks.Keys) {
            writer.Write((int)race);
            writer.Write(cell);
        }
    }

    private void ReadMarks(SharedReader reader) {
        for (int i = reader.ReadInt32(); i > 0; i--) {
            ShowMark((Race)reader.ReadInt32(), reader.ReadCell());
        }
    }

    public bool HasMyOrder(Vector2Int cell) {
        return _marks.ContainsKey((_network.MyRace.Value, cell));
    }

    public void Order(Vector2Int cell) {
        _network.NetworkDataHolder.OrderExploreServerRpc(_network.MyRace.Value, cell);
    }

    public void Cancel(Vector2Int cell) {
        _network.NetworkDataHolder.CancelExploreServerRpc(_network.MyRace.Value, cell);
    }

    public void ShowHint(Vector2Int cell) {
        if (_hint == null) {
            _hint = Object.Instantiate(_markPrefab);
            Color color = _hint.color;
            color.a = HintAlpha;
            _hint.color = color;
        }

        _hint.gameObject.SetActive(true);
        _hint.transform.position = new Vector3(cell.x, cell.y);
    }

    public void HideHint() {
        if (_hint != null) {
            _hint.gameObject.SetActive(false);
        }
    }

    public bool TryAddOrder(Race race, Vector2Int cell) {
        if (_orders.Any(o => o.Race == race && o.Cell == cell)) {
            return false;
        }

        List<Vector3> destinations = GetFreeCellsAround(cell);
        Vector3 center = new(cell.x, cell.y);
        IEnumerable<AI.Settler> settlers = _settlers.MySettlers(race)
            .Where(CanExplore)
            .OrderBy(s => GetDistance(s.transform.position, center));
        foreach (AI.Settler settler in settlers) {
            foreach (Vector3 destination in destinations) {
                if (!settler.Mover.HasPath(destination)) {
                    continue;
                }

                _orders.Add(new ExploreOrder {
                    Race = race, Cell = cell, Destination = destination, Closest = settler,
                    OpenForAllTime = Time.time + ClosestSettlerHeadStart
                });
                return true;
            }
        }

        return false;
    }

    // Этажи на карте далеко друг от друга, а в доме — один над другим
    private static float GetDistance(Vector2 from, Vector2 to) {
        int fromY = Mathf.RoundToInt(from.y), toY = Mathf.RoundToInt(to.y);
        Vector2 way = new(from.x - to.x, Storeys.GetGroundY(fromY) - Storeys.GetGroundY(toY));
        return way.magnitude + Mathf.Abs(Storeys.GetStorey(fromY) - Storeys.GetStorey(toY)) * Stairs.PathCost;
    }

    public bool RemoveOrder(Race race, Vector2Int cell) {
        return _orders.RemoveAll(o => o.Race == race && o.Cell == cell) > 0;
    }

    public ExploreOrder TakeOrder(AI.Settler settler) {
        ExploreOrder current = GetOrderOf(settler);
        if (current != null) {
            return current;
        }

        foreach (ExploreOrder order in _orders) {
            if (order.Race != settler.Race || order.Assigned != null && CanExplore(order.Assigned) || Time.time < order.NextTryTime ||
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

    public ExploreOrder GetOrderOf(AI.Settler settler) {
        return _orders.Find(o => o.Assigned == settler);
    }

    public void LeaveOrder(AI.Settler settler) {
        ExploreOrder order = GetOrderOf(settler);
        if (order != null) {
            order.Assigned = null;
            order.NextTryTime = Time.time + RetryDelay;
        }
    }

    public void FinishOrder(AI.Settler settler) {
        ExploreOrder order = GetOrderOf(settler);
        if (order != null) {
            _network.NetworkDataHolder.CancelExploreServerRpc(order.Race, order.Cell);
        }
    }

    public void ShowMark(Race race, Vector2Int cell) {
        if (_marks.ContainsKey((race, cell))) {
            return;
        }

        _marks[(race, cell)] = Object.Instantiate(_markPrefab, new Vector3(cell.x, cell.y), Quaternion.identity);
        UpdateMarksVisibility();
    }

    public void HideMark(Race race, Vector2Int cell) {
        if (_marks.Remove((race, cell), out SpriteRenderer mark)) {
            Object.Destroy(mark.gameObject);
        }
    }

    public void RefuseOrder(Race race, Vector2Int cell) {
        if (race == _network.MyRace.Value) {
            OnOrderRefused?.Invoke(cell);
        }
    }

    // Чужие отметки не показываем: у второго игрока своя разведка
    private void UpdateMarksVisibility() {
        foreach (((Race race, Vector2Int _), SpriteRenderer mark) in _marks) {
            mark.gameObject.SetActive(race == _network.MyRace.Value);
        }
    }

    private static bool CanExplore(AI.Settler settler) {
        return settler != null && !settler.Data.Dead && !settler.Data.tactical.IsTactical;
    }

    private List<Vector3> GetFreeCellsAround(Vector2Int cell) {
        List<Vector2Int> offsets = new();
        for (int x = -DestinationRadius; x <= DestinationRadius; x++)
        for (int y = -DestinationRadius; y <= DestinationRadius; y++) {
            offsets.Add(new Vector2Int(x, y));
        }

        return offsets
            .OrderBy(o => o.sqrMagnitude)
            .Select(o => new Vector3(cell.x + o.x, cell.y + o.y))
            .Where(c => _grid.OnMap(c) && !_grid.IsOccupiedPos(c))
            .Take(MaxDestinationsToCheck)
            .ToList();
    }

    public void Dispose() {
        _raceSubscription.Dispose();
    }
}
