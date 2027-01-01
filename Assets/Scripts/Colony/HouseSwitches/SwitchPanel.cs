using System.Collections.Generic;
using System.Linq;
using CodeBase.Services;
using UnityEngine;

// Щиток, котёл или водомер на стене: по клику открываются его автоматы или краны
[RequireComponent(typeof(Collider2D))]
public class SwitchPanel : Selectable {
    [SerializeField]
    private MainInfoData _info;

    // Спрятанное в стене выбирается только в этой линзе
    [SerializeField]
    private OverlayType _lens;

    private Vector2Int _cell;

    public IReadOnlyList<IHouseSwitch> Switches { get; private set; }

    // На срезанной стене он не нарисован, но в линзе видно, где он
    public override bool IsVisible {
        get {
            if (_lens != OverlayType.None && ServiceLocator.Container.Single<IOverlayService>().Current != _lens) {
                return false;
            }

            IFogOfWarService fog = ServiceLocator.Container.Single<IFogOfWarService>();
            return fog.IsOpened(_cell) && !fog.OpaqueRoofs.Any(r => r.Contains(_cell));
        }
    }

    public void Init(Vector2Int cell, IReadOnlyList<IHouseSwitch> switches) {
        _cell = cell;
        Switches = switches;
    }

    private void OnEnable() {
        ActiveObjects<SwitchPanel>.Add(this);
    }

    private void OnDisable() {
        ActiveObjects<SwitchPanel>.Remove(this);
    }

    public override object GetData(Race race) => new InfoDataCombined { MainInfoData = _info, Switches = Switches };
}
