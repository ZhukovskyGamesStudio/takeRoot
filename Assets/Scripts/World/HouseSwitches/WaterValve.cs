using System.Collections.Generic;
using UnityEngine;

// Кран на трубе: вводной у водомера, перед котлом или у прибора
public class WaterValve : IHouseToggle {
    private readonly HouseWater _water;
    private readonly ValveType _type;
    private readonly bool _hasHot;

    public Vector2Int Place { get; }
    public IReadOnlyList<Vector2Int> StandingCells { get; }
    public bool IsOn { get; private set; } = true;
    public int Number => 0;
    public bool IsLive => IsOn && (_type == ValveType.Main ? _water.HasColdBeforeMain : _water.HasCold);

    public string NameKey => _type switch { ValveType.Main => _water.Flat == 0 ? "кран дома" : "кран квартиры", ValveType.Boiler => "кран котла", _ => "кран" };

    public string StateKey {
        get {
            if (!IsOn) {
                return "перекрыт";
            }

            if (!IsLive) {
                return "нет воды";
            }

            return _type != ValveType.Tap ? "открыт" : _hasHot && !_water.HasHot ? "только холодная" : "есть вода";
        }
    }

    public WaterValve(HouseWater water, ValveType type, bool hasHot, Vector2Int place, IReadOnlyList<Vector2Int> standingCells) {
        _water = water;
        _type = type;
        _hasHot = hasHot;
        Place = place;
        StandingCells = standingCells;
    }

    public void Switch() {
        IsOn = !IsOn;
    }
}

public enum ValveType {
    Main,
    Boiler,
    Tap
}
