using System;
using System.Collections.Generic;
using System.Linq;
using LevelGeneration;
using UniRx;
using UnityEngine;

// Электричество дома целиком: вводной автомат, автоматы этажей и квартир. В частном доме всё это один щиток
public class HouseElectricity {
    private readonly Dictionary<(int storey, int flat), HousePower> _powers = new();
    private readonly Dictionary<Vector2Int, IReadOnlyList<IHouseSwitch>> _boards = new();

    // Автоматы щитов, которым не нашлось места на видной стене: до них дотягиваются от вводного
    private readonly List<IHouseSwitch> _hidden = new();

    // Вводной щит, а где он один, то и всё остальное
    public HousePower Main { get; }

    // getPosition — где на карте начало этажа
    public HouseElectricity(HousePlan house, Func<int, Vector2Int> getPosition, IReadOnlyReactiveProperty<bool> street) {
        List<HousePlan> storeys = house.AllStoreys.ToList();
        List<WirePoint> points = house.Wiring.Points;
        WiringPlan basement = house.Basement?.Wiring;
        // Вводной щит дома с подвалом может стоять в его электрощитовой
        WirePoint buried = basement?.Points.Find(p => p.Type == WirePointType.MainBoard);
        WirePoint main = buried ?? points.Find(p => p.Type == WirePointType.MainBoard) ?? points.Find(p => p.Type == WirePointType.Panel);
        Vector2Int panel = getPosition(buried == null ? 0 : Storeys.Basement) + main.Position;
        if (storeys.All(s => s.Wiring == null || s.Wiring.Points.All(p => p.Type != WirePointType.FloorBoard))) {
            Main = new HousePower(basement == null ? points : points.Concat(basement.Points), panel, street);
            return;
        }

        Main = new HousePower(Enumerable.Empty<WirePoint>(), panel, street);
        IReadOnlyReactiveProperty<bool> supply = Main.Watch(Circuits.Main).ToReadOnlyReactiveProperty();
        for (int i = 0; i < storeys.Count; i++) {
            if (storeys[i].Wiring != null) {
                AddStorey(storeys[i].Wiring, i, getPosition(i), supply);
            }
        }

        if (basement != null) {
            AddStorey(basement, Storeys.Basement, getPosition(Storeys.Basement), supply);
        }
    }

    public HousePower Get(int storey, int flat) => _powers.GetValueOrDefault((storey, flat)) ?? _powers.GetValueOrDefault((storey, 0)) ?? Main;

    // Что переключают в щите, который висит в этой клетке
    public IReadOnlyList<IHouseSwitch> GetSwitches(Vector2Int board) => _boards.GetValueOrDefault(board) ?? Main.Breakers.Concat(_hidden).ToList();

    private void AddStorey(WiringPlan wiring, int storey, Vector2Int position, IReadOnlyReactiveProperty<bool> supply) {
        List<WirePoint> boards = wiring.Points.Where(p => p.Type == WirePointType.FloorBoard).ToList();
        WiringPlan common = wiring.Flats.GetValueOrDefault(0) ?? wiring;
        Vector2Int first = boards.Count > 0 ? position + boards[0].Position : Main.Panel;
        HousePower shared = _powers[(storey, 0)] = new HousePower(common.Points, first, supply, 0, false);
        foreach ((int flat, WiringPlan plan) in wiring.Flats) {
            WirePoint panel = plan.Points.Find(p => p.Type == WirePointType.Panel);
            if (flat != 0 && panel != null) {
                HousePower power = _powers[(storey, flat)] = new HousePower(plan.Points, position + panel.Position, supply, flat);
                _boards[power.Panel] = power.Breakers;
            }
        }

        // Свет на этаже общий на все подъезды, и хватает одного щита, до которого можно дойти
        // А в подвале своего щита может и не быть
        if ((boards.Count > 0 || storey < 0) && boards.All(b => !b.IsSeen)) {
            _hidden.AddRange(shared.CreateBreakers(Main.Panel, storey < 0 ? storey : storey + 1));
        }

        foreach (WirePoint board in boards) {
            Vector2Int place = board.IsSeen ? position + board.Position : Main.Panel;
            // Кабель квартиры начинается у щита, от которого она питается
            IEnumerable<IHouseSwitch> flats = wiring.Flats.Where(f => f.Key != 0 && f.Value.Wires.ContainsKey(board.Position) && _powers.ContainsKey((storey, f.Key)))
                .OrderBy(f => f.Key).Select(f => new Breaker(_powers[(storey, f.Key)], Circuits.Street, place));
            if (board.IsSeen) {
                _boards[place] = shared.CreateBreakers(place).Concat(flats).ToList();
            } else {
                _hidden.AddRange(flats);
            }
        }
    }
}
