using System;
using System.Collections.Generic;
using System.Linq;
using LevelGeneration;
using UniRx;
using UnityEngine;

// Автоматы одного хозяина: частного дома, квартиры или этажа школы. Лампы и приборы следят, доходит ли до них ток
public class HousePower {
    private readonly ReactiveProperty<Circuits> _on;
    private readonly IReadOnlyReactiveProperty<bool> _supply;

    // Номер квартиры, 0 — отдельный дом или общее место, меньше нуля — магазин в жилом доме
    public int Flat { get; }

    // Стена, на которой висит щиток
    public Vector2Int Panel { get; }

    // Сверху вниз, вводной первым
    public IReadOnlyList<Breaker> Breakers { get; }

    // hasMain — есть ли свой вводной автомат. Свет на лестнице и этаж школы берут ток после вводного щита всего дома
    public HousePower(IEnumerable<WirePoint> points, Vector2Int panel, IReadOnlyReactiveProperty<bool> supply, int flat = 0, bool hasMain = true) {
        _supply = supply;
        Flat = flat;
        Panel = panel;
        Circuits used = points.Aggregate(Circuits.Main, (all, point) => all | point.Circuit) & ~Circuits.Street;
        Breakers = CreateBreakers(hasMain ? used : used & ~Circuits.Main, panel);
        _on = new ReactiveProperty<Circuits>(used | Circuits.Street);
    }

    // Те же автоматы в другом щите: они есть в каждом подъезде. storey — номер этажа, если щит стоит не на нём
    public List<Breaker> CreateBreakers(Vector2Int panel, int storey = 0) => CreateBreakers(Breakers.Aggregate(Circuits.None, (all, breaker) => all | breaker.Circuit), panel, storey);

    public bool IsOn(Circuits breaker) => (_on.Value & breaker) != 0;

    // Есть ли ток хотя бы от одного из автоматов
    public bool IsLive(Circuits circuits) => IsLive(_on.Value, _supply.Value, circuits);

    public void Switch(Circuits breaker) {
        _on.Value ^= breaker;
    }

    public IObservable<bool> Watch(Circuits circuit) => _on.CombineLatest(_supply, (on, isSupplied) => IsLive(on, isSupplied, circuit)).DistinctUntilChanged();

    private List<Breaker> CreateBreakers(Circuits circuits, Vector2Int panel, int storey = 0) {
        return Enum.GetValues(typeof(Circuits)).Cast<Circuits>().Where(c => c != Circuits.None && (circuits & c) != 0).Select(c => new Breaker(this, c, panel, storey)).ToList();
    }

    // Street — провод до щитка. У квартиры его отключает автомат на площадке
    private static bool IsLive(Circuits on, bool isSupplied, Circuits circuits) {
        if (!isSupplied || (on & Circuits.Street) == 0) {
            return false;
        }

        Circuits live = (on & Circuits.Main) != 0 ? on : Circuits.Street;
        return (live & circuits) != 0;
    }
}
