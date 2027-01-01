using System.Collections.Generic;
using System.Linq;
using LevelGeneration;
using UnityEngine;

// Автомат в щитке
public class Breaker : IHouseToggle {
    // Перед щитком может стоять мебель
    private static readonly Vector2Int[] Places = { new(0, -1), new(-1, -1), new(1, -1), new(0, -2), new(-1, -2), new(1, -2) };

    private readonly HousePower _house;
    private readonly int _storey;

    public Circuits Circuit { get; }
    public Vector2Int Place { get; }
    public IReadOnlyList<Vector2Int> StandingCells { get; }
    public int Number => Circuit == Circuits.Street ? Mathf.Abs(_house.Flat) : _storey;
    public bool IsOn => _house.IsOn(Circuit);
    public bool IsLive => _house.IsLive(Circuit);
    public string StateKey => !IsOn ? "выключен" : IsLive ? "включён" : "нет тока";

    public string NameKey => Circuit switch {
        // Автомат квартиры в щите на площадке
        Circuits.Street => _house.Flat < 0 ? "магазин {0}" : "квартира {0}",
        Circuits.Main => _house.Flat == 0 ? "весь дом" : _house.Flat < 0 ? "весь магазин" : "вся квартира",
        Circuits.Lamps => _storey > 0 ? "свет, этаж {0}" : _storey < 0 ? "свет в подвале" : "свет",
        Circuits.Sockets => _storey > 0 ? "розетки, этаж {0}" : _storey < 0 ? "розетки в подвале" : "розетки",
        Circuits.Kitchen => _storey > 0 ? "кухня, этаж {0}" : "кухня и ванная",
        Circuits.Stove => _storey > 0 ? "плита, этаж {0}" : "плита",
        _ => "второй этаж"
    };

    // place — щит, в котором он стоит. storey — номер этажа, который он отключает, если щит на другом. У подвала −1
    public Breaker(HousePower house, Circuits circuit, Vector2Int place, int storey = 0) {
        _house = house;
        _storey = storey;
        Circuit = circuit;
        Place = place;
        StandingCells = Places.Select(p => place + p).ToList();
    }

    public void Switch() {
        _house.Switch(Circuit);
    }
}
