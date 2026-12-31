using System.Collections.Generic;
using UnityEngine;

// Прибор, к которому подведена вода, или шкаф с рубильниками: в его окне видно, что в нём переключают
public class HouseTap : MonoBehaviour {
    // null, если это не водопроводный кран
    public WaterValve Valve { get; private set; }
    public bool HasWater => Valve is { IsLive: true };
    public IReadOnlyList<IHouseSwitch> Switches { get; private set; }

    public void Init(WaterValve valve) {
        Valve = valve;
        Switches = new[] { valve };
    }

    public void Init(IReadOnlyList<IHouseSwitch> switches) {
        Switches = switches;
    }

    private void OnEnable() {
        ActiveObjects<HouseTap>.Add(this);
    }

    private void OnDisable() {
        ActiveObjects<HouseTap>.Remove(this);
    }
}
