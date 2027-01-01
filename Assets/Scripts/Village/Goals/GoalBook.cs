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
        private readonly IDenService _den;
        private readonly IResearchService _research;
        private readonly GameClock _time;
        private bool _wasWinter;

        // Весна после зимы, а не та, с которой мог начаться год
        public bool HasSurvivedWinter { get; private set; }

        public GoalBook(GoalsConfig config, ColonyState colony, IPopulationService population, IWeatherService weather, IDenService den, IResearchService research, GameClock time) {
            _config = config;
            _colony = colony;
            _population = population;
            _weather = weather;
            _den = den;
            _research = research;
            _time = time;
        }

        public void Watch() {
            _wasWinter |= _weather.Season.Value == Season.Winter;
            HasSurvivedWinter |= _wasWinter && _weather.Season.Value == Season.Spring;
        }

        // Каждая цепочка показывает одну цель за раз
        public List<List<GoalPlan>> CreateChains() => new() { CreatePlants(), CreateRobots(), CreateHome(), CreateWinter(), CreateDen() };

        private List<GoalPlan> CreatePlants() => new() {
            new GoalPlan(Race.Plants, "Запасти воду")
                .Step("построить кулер", () => ActiveObjects<Cooler>.All.Count > 0)
                .Step("набрать воды", _colony.CountWater, () => FirstWater),
            new GoalPlan(Race.Plants, "Кровати для растений")
                .Count(() => _colony.CountBeds(Race.Plants), () => _population.Count(Race.Plants)),
            new GoalPlan(Race.Plants, "Вырастить поселенца")
                .Step("изучить проращивание", () => _research.IsResearched(Research.Sprouting))
                .Step("построить проращиватель", () => ActiveObjects<Germinator>.All.Count > 0)
                .Step("посадить семена", () => HasSprout() || HasGrown())
                .Step("дождаться всхода", HasGrown)
        };

        private List<GoalPlan> CreateRobots() => new() {
            new GoalPlan(Race.Robots, "Найти ток")
                .Step("найти розетку с током", () => _colony.HasLivePlace(Race.Robots))
                .Step("накопить заряд", _colony.CountCharge, () => FirstCharge),
            new GoalPlan(Race.Robots, "Кровати для роботов")
                .Count(() => _colony.CountBeds(Race.Robots), () => _population.Count(Race.Robots)),
            new GoalPlan(Race.Robots, "Починить робота")
                .Step("изучить починку роботов", () => _research.IsResearched(Research.RobotRepair))
                .Step("построить ремонтный стенд", () => ActiveObjects<RepairStand>.All.Count > 0)
                .Step("починить находку", HasRepaired)
        };

        private List<GoalPlan> CreateHome() => new() {
            new GoalPlan(Race.None, "Разведать комнаты")
                .Count(_colony.CountExploredRooms, () => _config.RoomsToExplore),
            new GoalPlan(Race.None, "Искать дальше")
                .Step("разведать комнаты дома", _colony.CountExploredRooms, () => Mathf.Min(_config.FarRoomsToExplore, _colony.RoomsAtHome))
                .Step("зайти в чужие дома", _colony.CountExploredHouses, () => _config.HousesToExplore)
        };

        private List<GoalPlan> CreateWinter() => new() {
            new GoalPlan(Race.None, "Подготовиться к зиме")
                .Step("кровати растений в тепле", _colony.CountWarmBeds, () => _population.Count(Race.Plants))
                .Step("растопить печку", _colony.HasOwnHeat)
                .Step("запас топлива", _colony.CountFuel, () => _config.FuelForWinter)
                .Step("запас воды", _colony.CountWater, () => _config.WaterForPlant * _population.Count(Race.Plants))
                .Step("запас заряда", _colony.CountCharge, () => _config.ChargeForRobot * _population.Count(Race.Robots))
                .OpenWhen(() => _time.Day >= _config.WinterReminderDay && !_wasWinter),
            new GoalPlan(Race.None, "Пережить зиму")
                .Count(GetWinterDays, GetWinterLength)
                .OpenWhen(() => _wasWinter)
        };

        private List<GoalPlan> CreateDen() => new() {
            new GoalPlan(Race.None, "Прогнать медведя")
                .Count(() => _den.IsCleared)
                .OpenWhen(() => _den.Den != null)
        };

        // Последний шаг закрывает только сама весна
        private int GetWinterDays() => HasSurvivedWinter ? int.MaxValue : _weather.DayOfSeason - 1;
        private int GetWinterLength() => HasSurvivedWinter ? 1 : _weather.DaysInSeason;

        private bool HasGrown() => _population.CountArrived(SettlerOrigin.Grown) > 0;
        private bool HasRepaired() => _population.CountArrived(SettlerOrigin.Repaired) + _population.CountArrived(SettlerOrigin.Assembled) > 0;

        private static bool HasSprout() {
            foreach (Germinator germinator in ActiveObjects<Germinator>.All) {
                if (germinator.IsGrowing) {
                    return true;
                }
            }

            return false;
        }
    }
}
