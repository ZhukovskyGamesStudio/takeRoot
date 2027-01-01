using System.Collections.Generic;
using LevelGeneration;
using UnityEngine;

// Рубильник или задвижка городской сети: в будке, тепловом пункте, шкафу, колодце или на вводе в дом
public class UtilitySwitch : IHouseToggle {
    private readonly DistrictUtilities _utilities;
    private readonly NetworkNode _node;
    private readonly NetworkKind _kind;

    public Vector2Int Place { get; }
    public IReadOnlyList<Vector2Int> StandingCells { get; }
    public int Number => 0;
    public bool IsOn => _utilities.Flow.IsOpen(_node, _kind);
    public bool IsLive => IsOn && HasSupply;

    public string NameKey => _node.Type switch {
        NetworkNodeType.Transformer => _kind == NetworkKind.Lighting ? "уличное освещение" : "линии к домам",
        NetworkNodeType.HeatPoint or NetworkNodeType.HeatChamber => _kind == NetworkKind.Heat ? "отопление" : "горячая вода",
        NetworkNodeType.GasPoint => "газ",
        NetworkNodeType.TelecomCabinet => "интернет домов",
        NetworkNodeType.Inlet => _kind == NetworkKind.Telecom ? "интернет дома" : "отопление дома",
        _ => "задвижка"
    };

    public string StateKey {
        get {
            if (!IsOn) {
                return IsElectric ? "выключено" : "закрыто";
            }

            if (IsLive) {
                return IsElectric ? "включено" : "открыто";
            }

            return _kind switch {
                NetworkKind.Heat => "нет тепла",
                NetworkKind.Gas => "нет газа",
                NetworkKind.Telecom => HasPower ? "нет связи" : "нет тока",
                _ => _kind.IsPower() ? "нет тока" : "нет воды"
            };
        }
    }

    private bool IsElectric => _kind.IsPower() || _kind == NetworkKind.Telecom;

    // Шкафу провайдера нужен ток дома, а в уличном шкафу только стекло и муфты
    private bool HasPower => _node.Type != NetworkNodeType.Inlet || _node.House == null || _utilities.Watch(_node.House, NetworkKind.LowVoltage).Value;

    // Будка делает из 10 кВ то, что выключает, а тепловой пункт — горячую воду из холодной
    private bool HasSupply => _node.Type switch {
        NetworkNodeType.Transformer => _utilities.Flow.IsLive(_node, NetworkKind.MidVoltage),
        NetworkNodeType.HeatPoint when _kind == NetworkKind.HotWater => _utilities.Flow.IsLive(_node, NetworkKind.Heat) && _utilities.Flow.IsLive(_node, NetworkKind.ColdWater),
        _ => _utilities.Flow.IsLive(_node, _kind) && (_kind != NetworkKind.Telecom || HasPower)
    };

    public UtilitySwitch(DistrictUtilities utilities, NetworkNode node, NetworkKind kind, Vector2Int place, IReadOnlyList<Vector2Int> standingCells) {
        _utilities = utilities;
        _node = node;
        _kind = kind;
        Place = place;
        StandingCells = standingCells;
    }

    public void Switch() {
        _utilities.Flow.SetOpen(_node, _kind, !IsOn);
    }
}
