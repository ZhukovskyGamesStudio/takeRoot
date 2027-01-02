using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    // Номера домов и отделка: соседние дома отличаются, дома одного двора похожи
    public class HouseStyler {
        // Пока не прошли все стили, ни один не повторяется
        private const int StylesInTurn = 6, LowRiseStyles = 3, ShedStyles = 2, TallStyles = 8, ApartmentStyles = 9;

        // Кирпич без отделки нарисован только для первого этажа
        private const int BrickStyle = 0;

        private readonly Random _random;
        private readonly DistrictPlan _plan;

        public HouseStyler(Random random, DistrictPlan plan) {
            _random = random;
            _plan = plan;
        }

        public void StyleAll() {
            NumberHouses();
            ChooseStyles();
            ChooseApartmentStyles();
            if (_plan.Houses.Any(h => h.Plan.IsLowRise)) {
                ChooseLowRiseStyles();
            }
        }

        // По порядку вдоль улицы, на одной стороне нечётные, на другой чётные. Таблички есть только нечётные, поэтому они у домов, которые видно спереди
        private void NumberHouses() {
            foreach (IGrouping<string, PlacedHouse> street in _plan.Houses.GroupBy(h => h.StreetName ?? "")) {
                int odd = 1, even = 2;
                foreach (PlacedHouse house in street.OrderBy(h => h.Position.x + h.Position.y * 0.1f)) {
                    ref int number = ref house.IsStreetOnNorth && !house.Plan.IsApartments ? ref even : ref odd;
                    house.Number = number;
                    number += 2;
                }
            }
        }

        private void ChooseStyles() {
            List<int> left = new();
            int previous = -1;
            foreach (PlacedHouse house in _plan.Houses.Where(h => h.Plan.IsPrivate)) {
                bool IsSuitable(int style) => style != previous && (style != BrickStyle || house.Plan.Upper == null);
                if (!left.Any(IsSuitable)) {
                    left.AddRange(Enumerable.Range(0, StylesInTurn));
                }

                List<int> suitable = left.Where(IsSuitable).ToList();

                house.StyleNumber = _random.Pick(suitable);
                left.Remove(house.StyleNumber);
                previous = house.StyleNumber;
            }
        }

        // Соседние малоэтажки отделаны по-разному
        private void ChooseLowRiseStyles() {
            int style = _random.Range(0, LowRiseStyles - 1);
            foreach (PlacedHouse house in _plan.Houses.Where(h => h.Plan.IsLowRise)) {
                style = (style + _random.Range(1, LowRiseStyles - 1)) % LowRiseStyles;
                house.StyleNumber = style;
            }
        }

        // Двор задаёт первый стиль, а дом рядом с таким же берёт следующий: в списке соседние стили из одной серии
        private void ChooseApartmentStyles() {
            const int near = 160;
            List<PlacedHouse> ready = new();
            foreach (PlacedHouse house in _plan.Houses.Where(h => h.Plan.IsApartments && !h.Plan.IsLowRise)) {
                int styles = house.Plan.IsTall ? TallStyles : ApartmentStyles;
                RectInt around = new(house.Area.position - Vector2Int.one * near, house.Area.size + Vector2Int.one * (near * 2));
                List<int> taken = ready.Where(h => h.Plan.IsTall == house.Plan.IsTall && h.Area.Overlaps(around)).Select(h => h.StyleNumber).ToList();
                house.StyleNumber %= styles;
                for (int i = 0; i < styles && taken.Contains(house.StyleNumber); i++) {
                    house.StyleNumber = (house.StyleNumber + 1) % styles;
                }

                ready.Add(house);
            }
        }
    }
}
