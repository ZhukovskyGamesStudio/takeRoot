using System.Collections.Generic;
using System.Linq;
using LevelGeneration;
using UniRx;
using UnityEngine;

// Вода во всём доме: у каждой квартиры свои краны, а в частном доме хозяин один на все этажи
public class HousePlumbing {
    private readonly Dictionary<int, HouseWater> _waters = new();
    private readonly IReadOnlyReactiveProperty<bool> _cold, _hot, _gas;

    // hot — горячая с улицы, null — её греет котёл. gas — на нём он работает
    public HousePlumbing(IReadOnlyReactiveProperty<bool> cold, IReadOnlyReactiveProperty<bool> hot, IReadOnlyReactiveProperty<bool> gas) {
        _cold = cold;
        _hot = hot;
        _gas = gas;
    }

    public void AddStorey(HousePlan plan, Vector2Int position) {
        foreach ((int flat, PlumbingPlan part) in FlatPlans.Get(plan.Plumbing)) {
            Get(flat).AddStorey(plan, part, position);
        }
    }

    public HouseWater Get(int flat) {
        if (!_waters.TryGetValue(flat, out HouseWater water)) {
            _waters[flat] = water = new HouseWater(flat, _cold, _hot, _gas);
        }

        return water;
    }

    // null, если прибор не подключён
    public WaterValve GetValve(FurniturePlan device) => _waters.Values.Select(w => w.GetValve(device)).FirstOrDefault(v => v != null);
}
