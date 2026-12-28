using System.Linq;
using CodeBase.Services;
using UnityEngine;

// Щиток на стене: по клику открываются его автоматы
[RequireComponent(typeof(Collider2D))]
public class ElectricPanel : Selectable {
    [SerializeField]
    private MainInfoData _info;

    private HousePower _house;

    // Щиток на срезанной стене не нарисован, но в линзе видно, где он
    public override bool IsVisible {
        get {
            IFogOfWarService fog = ServiceLocator.Container.Single<IFogOfWarService>();
            return fog.IsOpened(_house.Panel) && !fog.OpaqueRoofs.Any(r => r.Contains(_house.Panel));
        }
    }

    public void Init(HousePower house) {
        _house = house;
    }

    public override object GetData(Race race) => new InfoDataCombined { MainInfoData = _info, Panel = _house };
}
