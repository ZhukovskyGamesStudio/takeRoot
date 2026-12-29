using System.Collections.Generic;
using System.Linq;
using LevelGeneration;
using UnityEngine;

// Автомат в щитке
public class Breaker : IHouseSwitch {
    // Перед щитком может стоять мебель
    private static readonly Vector2Int[] Places = { new(0, -1), new(-1, -1), new(1, -1), new(0, -2), new(-1, -2), new(1, -2) };

    private readonly HousePower _house;

    public Circuits Circuit { get; }
    public Vector2Int Place => _house.Panel;
    public IReadOnlyList<Vector2Int> StandingCells { get; }
    public bool IsOn => _house.IsOn(Circuit);
    public bool IsLive => _house.IsLive(Circuit);
    public string StateKey => !IsOn ? "выключен" : IsLive ? "включён" : "нет тока";

    public string NameKey => Circuit switch {
        Circuits.Main => "весь дом",
        Circuits.Lamps => "свет",
        Circuits.Sockets => "розетки",
        Circuits.Kitchen => "кухня и ванная",
        Circuits.Stove => "плита",
        _ => "второй этаж"
    };

    public Breaker(HousePower house, Circuits circuit) {
        _house = house;
        Circuit = circuit;
        StandingCells = Places.Select(p => house.Panel + p).ToList();
    }

    public void Switch() {
        _house.Switch(Circuit);
    }
}
