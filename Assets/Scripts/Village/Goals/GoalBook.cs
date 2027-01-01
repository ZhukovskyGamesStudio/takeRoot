using System.Collections.Generic;
using UnityEngine;

namespace Survival {
    // Все цели первой партии по порядку. Как их выполнить, пишет справочник
    public class GoalBook {
        private const int FirstWater = 40, FirstCharge = 100;

        private readonly GoalsConfig _config;
        private readonly ColonyState _colony;
        private readonly IPopulationService _population;
        private readonly IWeatherService _weather;
        private readonly GameClock _time;
        private bool _wasWinter;

        // Весна после зимы, а не та, с которой мог начаться год
        public bool HasSurvivedWinter { get; private set; }

        public GoalBook(GoalsConfig config, ColonyState colony, IPopulationService population, IWeatherService weather, GameClock time) {
            _config = config;
            _colony = colony;
            _population = population;
            _weather = weather;
            _time = time;
        }

        public void Watch() {
            _wasWinter |= IsWinter;
            HasSurvivedWinter |= _wasWinter && _weather.Season.Value == Season.Spring;
        }

        // Каждая цепочка показывает одну цель за раз
        public List<List<GoalPlan>> CreateChains() => new() { CreatePlants(), CreateRobots(), CreateHome(), CreateWinter() };

        private List<GoalPlan> CreatePlants() => new() {
            new GoalPlan(Race.Plants, "Запасти воду", _colony.CountWater, () => FirstWater),
            new GoalPlan(Race.Plants, "Кровати для растений", () => _colony.CountBeds(Race.Plants), () => _population.Count(Race.Plants)),
            new GoalPlan(Race.Plants, "Вырастить поселенца", () => _population.CountArrived(SettlerOrigin.Grown) > 0)
        };

        private List<GoalPlan> CreateRobots() => new() {
            new GoalPlan(Race.Robots, "Накопить заряд", _colony.CountCharge, () => FirstCharge),
            new GoalPlan(Race.Robots, "Кровати для роботов", () => _colony.CountBeds(Race.Robots), () => _population.Count(Race.Robots)),
            new GoalPlan(Race.Robots, "Починить робота", () => _population.CountArrived(SettlerOrigin.Repaired) + _population.CountArrived(SettlerOrigin.Assembled) > 0)
        };

        private List<GoalPlan> CreateHome() => new() {
            new GoalPlan(Race.None, "Разведать комнаты", _colony.CountExploredRooms, () => _config.RoomsToExplore),
            new GoalPlan(Race.None, "Чужие дома", _colony.CountExploredHouses, () => _config.HousesToExplore)
        };

        private List<GoalPlan> CreateWinter() => new() {
            new GoalPlan(Race.None, "Пережить зиму", GetWinterDays, GetWinterLength)
                .OpenWhen(() => _wasWinter || _time.Day >= _config.WinterReminderDay)
        };

        // Пока зимы нет, считать нечего. Закрывает цель только сама весна
        private int GetWinterDays() => HasSurvivedWinter ? int.MaxValue : IsWinter ? _weather.DayOfSeason - 1 : 0;
        private int GetWinterLength() => IsWinter ? _weather.DaysInSeason : 1;
        private bool IsWinter => _weather.Season.Value == Season.Winter;
    }
}
