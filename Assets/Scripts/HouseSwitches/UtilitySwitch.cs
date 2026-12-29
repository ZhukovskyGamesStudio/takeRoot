using System.Collections.Generic;
using LevelGeneration;
using UnityEngine;

// Рубильник или задвижка городской сети: в будке, тепловом пункте, шкафу, колодце или на вводе в дом
public class UtilitySwitch : IHouseSwitch {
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
        NetworkNodeType.Inlet => "отопление дома",
        _ => "задвижка"
    };

    public string StateKey {
        get {
            if (!IsOn) {
                return _kind.IsPower() ? "выключено" : "закрыто";
            }

            if (IsLive) {
                return _kind.IsPower() ? "включено" : "открыто";
            }

            return _kind switch {
                NetworkKind.Heat => "нет тепла",
                NetworkKind.Gas => "нет газа",
                _ => _kind.IsPower() ? "нет тока" : "нет воды"
            };
        }
    }

    // Будка делает из 10 кВ то, что выключает, а тепловой пункт — горячую воду из холодной
    private bool HasSupply => _node.Type switch {
        NetworkNodeType.Transformer => _utilities.Flow.IsLive(_node, NetworkKind.MidVoltage),
        NetworkNodeType.HeatPoint when _kind == NetworkKind.HotWater => _utilities.Flow.IsLive(_node, NetworkKind.Heat) && _utilities.Flow.IsLive(_node, NetworkKind.ColdWater),
        _ => _utilities.Flow.IsLive(_node, _kind)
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
