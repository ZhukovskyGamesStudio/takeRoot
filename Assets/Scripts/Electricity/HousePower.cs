using System;
using System.Collections.Generic;
using System.Linq;
using LevelGeneration;
using UniRx;
using UnityEngine;

// Щиток дома: какие автоматы в нём есть и какие включены. Лампы и приборы следят, доходит ли до них ток
public class HousePower {
    private readonly ReactiveProperty<Circuits> _on;

    // Стена, на которой висит щиток
    public Vector2Int Panel { get; }

    // Сверху вниз, вводной первым
    public IReadOnlyList<Breaker> Breakers { get; }

    public HousePower(HousePlan house, Vector2Int position) {
        Panel = position + house.Wiring.Points.Find(p => p.Type == WirePointType.Panel).Position;
        Circuits used = house.Wiring.Points.Aggregate(Circuits.Main, (all, point) => all | point.Circuit);
        Breakers = Enum.GetValues(typeof(Circuits)).Cast<Circuits>().Where(c => c is not (Circuits.None or Circuits.Street) && (used & c) != 0).Select(c => new Breaker(this, c)).ToList();
        _on = new ReactiveProperty<Circuits>(used | Circuits.Street);
    }

    public bool IsOn(Circuits breaker) => (_on.Value & breaker) != 0;

    // Есть ли ток хотя бы от одного из автоматов
    public bool IsLive(Circuits circuits) => IsLive(_on.Value, circuits);

    public void Switch(Circuits breaker) {
        _on.Value ^= breaker;
    }

    public IObservable<bool> Watch(Circuits circuit) => _on.Select(on => IsLive(on, circuit)).DistinctUntilChanged();

    private static bool IsLive(Circuits on, Circuits circuits) {
        Circuits live = (on & Circuits.Main) != 0 ? on : on & Circuits.Street;
        return (live & circuits) != 0;
    }
}
